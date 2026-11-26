"""Real-engine integration/stress tests against the exported C ABI (no mocks)."""
import argparse
import ctypes
import json
import pathlib
import threading
import time

parser = argparse.ArgumentParser()
parser.add_argument('--library', type=pathlib.Path, default=pathlib.Path('Assets/Plugins/Stockfish/Windows/x86_64/stockfish_bridge.dll'))
parser.add_argument('--plies', type=int, default=120)
parser.add_argument('--cycles', type=int, default=10)
args = parser.parse_args()
sf = ctypes.CDLL(str(args.library.resolve()))
sf.sf_send_command.argtypes = [ctypes.c_char_p]
sf.sf_read_line.argtypes = [ctypes.c_void_p, ctypes.c_int32, ctypes.POINTER(ctypes.c_int32), ctypes.c_int32]
sf.sf_get_last_error.argtypes = [ctypes.c_void_p, ctypes.c_int32]
buffer = ctypes.create_string_buffer(65536)
transcript = []
checks = []
started = time.monotonic()

def error():
    temp = ctypes.create_string_buffer(4096)
    sf.sf_get_last_error(temp, len(temp))
    return temp.value.decode()

def send(command):
    assert sf.sf_send_command(command.encode()) == 0, (command, error())

def read(timeout=250):
    needed = ctypes.c_int32()
    code = sf.sf_read_line(buffer, len(buffer), ctypes.byref(needed), timeout)
    assert code in (0, 1, -1), (code, needed.value, error())
    if code == 1:
        line = buffer.value.decode('utf-8')
        transcript.append(line)
        return line
    return None

def until(predicate, timeout=15):
    deadline = time.monotonic() + timeout
    lines = []
    while time.monotonic() < deadline:
        line = read()
        if line is not None:
            lines.append(line)
            if predicate(line): return lines
    raise AssertionError(('Response timeout', lines[-10:], error()))

def ready(command=None):
    if command: send(command)
    send('isready')
    return until(lambda line: line == 'readyok')

def search(position='position startpos', go='go depth 6'):
    ready(position)
    send(go)
    return until(lambda line: line.startswith('bestmove '))

def passed(name):
    checks.append(name)
    print('PASS', name, flush=True)

def private_bytes():
    if not hasattr(ctypes, 'windll'): return None
    from ctypes import wintypes
    class Counters(ctypes.Structure):
        _fields_ = [('cb', wintypes.DWORD), ('faults', wintypes.DWORD)] + [(s, ctypes.c_size_t) for s in
            ('peak_working', 'working', 'peak_paged', 'paged', 'peak_nonpaged', 'nonpaged', 'pagefile', 'peak_pagefile', 'private')]
    info = Counters()
    info.cb = ctypes.sizeof(info)
    ctypes.windll.kernel32.GetCurrentProcess.restype = wintypes.HANDLE
    ctypes.windll.psapi.GetProcessMemoryInfo.argtypes = [wintypes.HANDLE, ctypes.c_void_p, wintypes.DWORD]
    assert ctypes.windll.psapi.GetProcessMemoryInfo(ctypes.windll.kernel32.GetCurrentProcess(), ctypes.byref(info), info.cb)
    return info.private

try:
    assert sf.sf_abi_version() == 1
    assert sf.sf_initialize() == 0, error()
    assert sf.sf_is_initialized() == 1
    passed('initialize / ABI')
    # The network verification line must be retained when the buffer is too short.
    tiny = ctypes.create_string_buffer(2)
    needed = ctypes.c_int32()
    assert sf.sf_read_line(tiny, 2, ctypes.byref(needed), 1000) == -2 and needed.value > 2
    first = read()
    assert 'NNUE evaluation using nn-1a298aa575a0.nnue' in first, first
    passed('embedded NNUE verified / caller buffer retry')
    send('uci')
    lines = until(lambda line: line == 'uciok')
    assert any(line.startswith('id name Stockfish 19') for line in lines)
    assert any('option name Threads' in line for line in lines)
    ready()
    ready('setoption name Threads value 2')
    ready('setoption name Hash value 32')
    ready('ucinewgame')
    passed('UCI handshake / isready / Threads 2 / Hash 32 / newgame')
    lines = search(go='go depth 10')
    assert 'bestmove (none)' not in lines[-1]
    assert any('info depth 10 ' in line for line in lines), lines[-3:]
    assert any('NNUE evaluation using' in line for line in lines)
    lines = search('position startpos moves e2e4 e7e5', 'go movetime 500')
    assert lines[-1].startswith('bestmove ')
    passed('depth 10 / position moves / movetime 500 / genuine NNUE search')
    lines = search('position fen 7k/8/5K2/6Q1/8/8/8/8 b - - 0 1')
    assert lines[-1].split()[1] == 'h8h7', lines[-1]
    lines = search('position fen 7k/6Q1/6K1/8/8/8/8/8 b - - 0 1')
    assert lines[-1].split()[1] in ('(none)', '0000')
    assert any('score mate 0' in line for line in lines)
    lines = search('position fen 7k/5Q2/6K1/8/8/8/8/8 b - - 0 1')
    assert lines[-1].split()[1] in ('(none)', '0000')
    passed('known FEN / single legal move / checkmate / stalemate')
    ready('position startpos')
    send('go infinite')
    until(lambda line: line.startswith('info depth 6 '))
    start = time.monotonic()
    send('isready')
    until(lambda line: line == 'readyok')
    send('stop')
    until(lambda line: line.startswith('bestmove '))
    assert time.monotonic() - start < 5
    passed('infinite search / isready during search / immediate stop')
    for command in ('unknown_command', 'position fen broken', 'go depth nope', 'go depth -1', 'go perft 10',
                    'setoption name Threads value 999999', 'setoption name Hash value -1',
                    'setoption name EvalFile value missing.nnue', 'setoption name Debug Log File value log.txt'):
        send(command)
        until(lambda line: line.startswith('info string error'))
        ready('position startpos')
    for command in (b'uci\nisready', b'\xc3\xa9', b''):
        assert sf.sf_send_command(command) < 0
    lines = search()
    passed('malformed / unknown / unsafe commands rejected; subsequent search survives')
    moves = []
    ready('setoption name Threads value 1')
    ready('setoption name Hash value 16')
    warm_memory = private_bytes()
    for ply in range(args.plies):
        lines = search('position startpos' + (' moves ' + ' '.join(moves) if moves else ''), 'go depth 3')
        move = lines[-1].split()[1]
        if move in ('(none)', '0000'): break
        moves.append(move)
    end_memory = private_bytes()
    if warm_memory and end_memory:
        assert end_memory - warm_memory < 64 * 1024 * 1024, (warm_memory, end_memory)
    passed(f'consecutive searches / self-play {len(moves)} half-moves / bounded private memory')
    # Exercise backpressure with critical messages only, then drain all accepted replies.
    sent = 0
    for _ in range(4700):
        if sf.sf_send_command(b'isready') == 0: sent += 1
        else: time.sleep(.001)
    received = 0
    while received < sent:
        if read(1000) == 'readyok': received += 1
    assert received == sent
    passed(f'output backpressure: all {sent} accepted readyok responses preserved')
    ready('position startpos')
    send('go infinite')
    until(lambda line: line.startswith('info depth 5 '))
    accepted = 0
    for _ in range(4700):
        if sf.sf_send_command(b'isready') == 0: accepted += 1
        else: time.sleep(.001)
    for _ in range(1000):
        assert sf.sf_send_command(b'stop') == 0, 'Stop must remain available under input/output backpressure'
    ready_received = 0
    best_received = False
    deadline = time.monotonic() + 15
    while ready_received < accepted or not best_received:
        assert time.monotonic() < deadline, 'Backpressure stop deadlocked'
        line = read(1000)
        if line == 'readyok': ready_received += 1
        if line and line.startswith('bestmove '): best_received = True
    info_dropped = sf.sf_output_dropped()
    assert info_dropped > 0, 'Stress did not exercise info shedding'
    passed(f'congested search: {accepted} readyok + bestmove preserved, {info_dropped} info lines shed, 1000 stops accepted')
    ready('position startpos')
    send('go infinite')
    until(lambda line: line.startswith('info depth 4 '))
    assert sf.sf_shutdown() == 0
    assert sf.sf_is_initialized() == 0
    passed('shutdown during active search')
    memories = []
    for cycle in range(args.cycles):
        assert sf.sf_initialize() == 0, error()
        send('uci')
        lines = until(lambda line: line == 'uciok')
        assert any('option name Hash' in line for line in lines), 'option order lost on reinitialization'
        search(go='go movetime 10')
        send('quit')
        deadline = time.monotonic() + 5
        while sf.sf_is_initialized() and time.monotonic() < deadline: read(20)
        assert not sf.sf_is_initialized()
        assert sf.sf_shutdown() == 0
        memories.append(private_bytes())
    if memories[0] and memories[-1]: assert memories[-1] - memories[0] < 64 * 1024 * 1024
    passed(f'quit does not exit host / reinitialization / {args.cycles} lifecycle cycles / memory stability')
    for cycle in range(25):
        assert sf.sf_initialize() == 0, error()
        send('go infinite')
        assert sf.sf_shutdown() == 0
    passed('25 immediate go/shutdown races without deadlock')
finally:
    sf.sf_shutdown()
    report = {'checks': checks, 'elapsedSeconds': round(time.monotonic() - started, 2),
              'privateBytesBeforeSimulation': globals().get('warm_memory'),
              'privateBytesAfterSimulation': globals().get('end_memory'),
              'lifecyclePrivateBytes': globals().get('memories'), 'backpressureInfoDropped': globals().get('info_dropped'), 'moves': globals().get('moves', [])}
    target = pathlib.Path('Build/Stockfish/test-results')
    target.mkdir(parents=True, exist_ok=True)
    (target / 'native-results.json').write_text(json.dumps(report, indent=2))
    (target / 'native-transcript.txt').write_text('\n'.join(transcript), encoding='utf-8')
