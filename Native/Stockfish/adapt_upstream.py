"""Generate the small host-safe adaptation; never edit the pinned checkout."""
import pathlib
import shutil
import sys

source, target = map(pathlib.Path, sys.argv[1:3])
shutil.copytree(source, target, dirs_exist_ok=True)

def edit(name, transform):
    path = target / name
    path.write_text(transform(path.read_text(encoding="utf-8")), encoding="utf-8")

def replace_once(text, old, new):
    if text.count(old) != 1:
        raise RuntimeError("Upstream changed; review adaptation: " + old[:90])
    return text.replace(old, new, 1)

def adapt_uci(text):
    text = text.replace('#include "uci.h"', '#include "uci.h"\n#include "bridge_output.h"\n#include <stdexcept>')
    start = text.index('void UCIEngine::print_info_string(')
    end = text.index('UCIEngine::UCIEngine(', start)
    text = text[:start] + '''void UCIEngine::print_info_string(std::string_view str) {
    for (const auto& line : split(str, "\\n"))
        if (!is_whitespace(line)) sf_emit("info string " + std::string(line));
}

''' + text[end:]
    start = text.index('void UCIEngine::loop()')
    body = text.index('        currentCmd = cmd;', start)
    end = text.index('        // Add custom non-UCI commands', body)
    dispatch = text[body:end]
    text = text[:start] + '''void UCIEngine::dispatch(const std::string& cmd) {
    std::string token;
''' + dispatch + '''    else if (!token.empty())
        sf_emit("info string error unsupported command: " + token);
}

''' + text[text.index('Search::LimitsType UCIEngine::parse_limits', end):]
    start = text.index('void UCIEngine::on_bestmove(')
    end = text.index('void UCIEngine::terminate_on_critical_error(', start)
    text = text[:start] + '''void UCIEngine::on_bestmove(std::string_view bestmove, std::string_view ponder) {
    std::string line = "bestmove " + std::string(bestmove);
    if (!ponder.empty()) line += " ponder " + std::string(ponder);
    sf_emit(line);
}

''' + text[end:]
    text = text.replace('std::exit(1);', 'throw std::runtime_error(message);')
    return text.replace('sync_cout <<', 'BridgeStream() <<').replace('sync_endl', 'std::endl')

edit('uci.cpp', adapt_uci)
edit('uci.h', lambda s: replace_once(s, '    void loop();', '''    void dispatch(const std::string& cmd);
    void stop_engine() { engine.stop(); }
    void wait_engine() { engine.wait_for_search_finished(); }
    void verify_engine() { engine.verify_network(); }
    ~UCIEngine() { engine.stop(); engine.wait_for_search_finished(); }'''))
edit('ucioption.cpp', lambda s: s.replace('#include "ucioption.h"', '#include "ucioption.h"\n#include "bridge_output.h"')
     .replace('static usize insert_order = 0;', 'usize insert_order = options_map.size();')
     .replace('sync_cout <<', 'BridgeStream() <<').replace('sync_endl', 'std::endl'))
edit('nnue/network.cpp', lambda s: s.replace('#include "network.h"', '#include "network.h"\n#include <stdexcept>')
     .replace('exit(EXIT_FAILURE);', 'throw std::runtime_error("Embedded NNUE verification failed");'))
# Use one local NUMA domain and no system-wide shared mappings inside a game process.
edit('engine.cpp', lambda s: s.replace('NumaConfig::from_system(DefaultNumaPolicy)', 'NumaConfig{}'))
edit('shm.h', lambda s: s.replace('#if defined(_WIN32)', '#if defined(_WIN32) && !defined(SF_LOCAL_NETWORK)')
     .replace('#elif defined(USE_UNIX_SHM)', '#elif defined(USE_UNIX_SHM) && !defined(SF_LOCAL_NETWORK)'))
# These allocations run on the command worker and can be reported through the ABI.
edit('memory.h', lambda s: s.replace('#define MEMORY_H_INCLUDED', '#define MEMORY_H_INCLUDED\n#include <new>')
     .replace('std::exit(EXIT_FAILURE);', 'throw std::bad_alloc();'))
edit('tt.cpp', lambda s: s.replace('#include "tt.h"', '#include "tt.h"\n#include <new>')
     .replace('exit(EXIT_FAILURE);', 'throw std::bad_alloc();'))
