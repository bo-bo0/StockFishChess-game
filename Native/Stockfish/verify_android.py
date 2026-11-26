"""Verify all ELF load segments, native dependencies and ZIP offsets in a built APK."""
import argparse
import hashlib
import json
import pathlib
import struct
import zipfile

SYSTEM_LIBRARIES = {'libc.so', 'libm.so', 'libdl.so', 'liblog.so', 'libandroid.so', 'libjnigraphics.so',
                    'libEGL.so', 'libGLESv1_CM.so', 'libGLESv2.so', 'libGLESv3.so', 'libOpenSLES.so',
                    'libvulkan.so', 'libz.so', 'libmediandk.so', 'libaaudio.so', 'libnativewindow.so'}

def elf_info(data):
    assert data[:6] == b'\x7fELF\x02\x01', 'Expected little-endian ELF64'
    offset = struct.unpack_from('<Q', data, 32)[0]
    entry_size, count = struct.unpack_from('<HH', data, 54)
    headers = [struct.unpack_from('<IIQQQQQQ', data, offset + i * entry_size) for i in range(count)]
    loads = [h for h in headers if h[0] == 1]
    assert loads and all(h[7] >= 16384 and (h[3] - h[2]) % h[7] == 0 for h in loads), 'ELF LOAD segments are not 16 KB compatible'
    dependencies = []
    dynamic = next((h for h in headers if h[0] == 2), None)
    if dynamic:
        tags = []
        for i in range(dynamic[2], dynamic[2] + dynamic[5], 16):
            tag, value = struct.unpack_from('<qQ', data, i)
            if tag == 0: break
            tags.append((tag, value))
        string_address = next(value for tag, value in tags if tag == 5)
        header = next(h for h in loads if h[3] <= string_address < h[3] + h[5])
        strings = header[2] + string_address - header[3]
        for tag, value in tags:
            if tag == 1:
                end = data.index(b'\0', strings + value)
                dependencies.append(data[strings + value:end].decode())
    return {'machine': struct.unpack_from('<H', data, 18)[0], 'loadAlignments': [h[7] for h in loads], 'dependencies': dependencies}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('apk', type=pathlib.Path)
    args = parser.parse_args()
    lock_path = pathlib.Path(__file__).resolve().parent / 'stockfish.lock.json'
    lock = json.loads(lock_path.read_text())
    report = {'apk': str(args.apk), 'libraries': []}
    with zipfile.ZipFile(args.apk) as apk, args.apk.open('rb') as raw:
        entries = [e for e in apk.infolist() if e.filename.startswith('lib/') and e.filename.endswith('.so')]
        assert entries, 'No native libraries in APK'
        names = {e.filename.rsplit('/', 1)[-1] for e in entries}
        bridge_seen = False
        for entry in entries:
            data = apk.read(entry)
            info = elf_info(data)
            assert all(dep in names or dep in SYSTEM_LIBRARIES for dep in info['dependencies']), ('Unpackaged dependency', entry.filename, info)
            raw.seek(entry.header_offset)
            header = raw.read(30)
            name_length, extra_length = struct.unpack_from('<HH', header, 26)
            file_offset = entry.header_offset + 30 + name_length + extra_length
            info.update({'name': entry.filename, 'bytes': entry.file_size, 'zipStored': entry.compress_type == zipfile.ZIP_STORED, 'zipDataOffset': file_offset})
            if info['zipStored']: assert file_offset % 16384 == 0, ('ZIP native library alignment', info)
            if entry.filename.endswith('/libstockfish_bridge.so'):
                assert info['machine'] == 183, 'Required player must package ARM64 Stockfish'
                info['sha256'] = hashlib.sha256(data).hexdigest()
                plugin = lock_path.parent.parent.parent / 'Assets/Plugins/Stockfish/Android/arm64-v8a/libstockfish_bridge.so'
                if plugin.exists():
                    with plugin.open('rb') as stream: expected = hashlib.file_digest(stream, 'sha256').hexdigest()
                    assert info['sha256'] == expected, 'APK contains an older/different Stockfish plugin'
                network_path = lock_path.parent / 'networks' / lock['network']
                with network_path.open('rb') as network:
                    prefix = network.read(64)
                network_offset = data.find(prefix)
                assert network_offset >= 0, 'Embedded NNUE absent'
                digest = hashlib.sha256(memoryview(data)[network_offset:network_offset + network_path.stat().st_size]).hexdigest()
                assert digest == lock['networkSha256'], 'Embedded NNUE hash differs'
                info['embeddedNnueSha256'] = digest
                bridge_seen = True
            report['libraries'].append(info)
            print('PASS', entry.filename, 'ELF 16 KB', 'ZIP 16 KB' if info['zipStored'] else 'compressed/extracted', flush=True)
        assert bridge_seen, 'Stockfish plugin absent from APK'
    destination = pathlib.Path('Build/Stockfish/test-results/android-package.json')
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(json.dumps(report, indent=2))
    print('PASS all native dependencies packaged or Android system libraries; pinned NNUE embedded')

if __name__ == '__main__':
    main()
