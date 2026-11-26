#include "stockfish_bridge.h"
#include "bridge_output.h"
#include "attacks.h"
#include "position.h"
#include "uci.h"
#include "tune.h"
#include <algorithm>
#include <atomic>
#include <chrono>
#include <condition_variable>
#include <cstring>
#include <deque>
#include <memory>
#include <mutex>
#include <sstream>
#include <stdexcept>
#include <thread>
#include <vector>

namespace {
constexpr size_t MaxInput = 256, MaxOutput = 4096, MaxCommandBytes = 65535;
std::mutex lifecycleMutex, queueMutex, engineMutex, errorMutex;
std::condition_variable inputReady, outputReady, outputSpace, startupReady;
std::deque<std::string> input, output;
std::thread worker;
Stockfish::UCIEngine* activeEngine = nullptr;
std::atomic<bool> initialized{false}, stopping{true}, searching{false};
std::atomic<int32_t> dropped{0};
bool startupDone = false, accepting = false;
std::string lastError;

void error(const std::string& message) noexcept {
    try { std::lock_guard<std::mutex> lock(errorMutex); lastError = message; } catch (...) {}
}

bool critical(const std::string& line) {
    return line.rfind("info ", 0) != 0 || line.rfind("info string error", 0) == 0
        || line.find("CRITICAL ERROR") != std::string::npos;
}

void emitLine(std::string line) {
    if (line.empty()) return;
    const bool important = critical(line);
    std::unique_lock<std::mutex> lock(queueMutex);
    if (stopping) return;
    if (!important && output.size() >= MaxOutput - 128) { ++dropped; return; }
    if (important && output.size() >= MaxOutput) {
        auto it = std::find_if(output.begin(), output.end(), [](const auto& s) { return !critical(s); });
        if (it != output.end()) { output.erase(it); ++dropped; }
        else outputSpace.wait(lock, [] { return stopping || output.size() < MaxOutput; });
    }
    if (stopping) return;
    output.push_back(std::move(line));
    lock.unlock();
    outputReady.notify_one();
}

std::vector<std::string> tokens(const std::string& command) {
    std::istringstream stream(command);
    std::vector<std::string> result;
    std::string token;
    while (stream >> token) result.push_back(token);
    return result;
}

long long number(const std::string& value, long long min, long long max) {
    size_t used = 0;
    auto parsed = std::stoll(value, &used);
    if (used != value.size() || parsed < min || parsed > max)
        throw std::invalid_argument("Numeric argument outside supported range: " + value);
    return parsed;
}

void validate(const std::vector<std::string>& t) {
    const auto& verb = t[0];
    if (verb == "go") {
        if (t.size() < 2) throw std::invalid_argument("Use a search limit or go infinite");
        for (size_t i = 1; i < t.size(); ++i) {
            const auto& name = t[i];
            if (name == "infinite" || name == "ponder") continue;
            if (name == "searchmoves") {
                if (++i == t.size()) throw std::invalid_argument("Missing searchmoves");
                for (; i < t.size(); ++i) {
                    const auto& move = t[i];
                    if (move.size() < 4 || move.size() > 5
                        || move[0] < 'a' || move[0] > 'h' || move[1] < '1' || move[1] > '8'
                        || move[2] < 'a' || move[2] > 'h' || move[3] < '1' || move[3] > '8'
                        || (move.size() == 5 && std::string("qrbn").find(move[4]) == std::string::npos))
                        throw std::invalid_argument("Invalid search move");
                }
                break;
            }
            long long min = 0, max = 86400000;
            if (name == "depth" || name == "mate") { min = 1; max = 128; }
            else if (name == "nodes") { min = 1; max = 1000000000000LL; }
            else if (name == "movetime") min = 1;
            else if (name == "movestogo") { min = 1; max = 1000; }
            else if (name != "wtime" && name != "btime" && name != "winc" && name != "binc")
                throw std::invalid_argument("Unsupported go parameter: " + name);
            if (++i == t.size()) throw std::invalid_argument("Missing go argument");
            number(t[i], min, max);
        }
    } else if (verb == "position") {
        if (t.size() < 2 || (t[1] != "startpos" && t[1] != "fen"))
            throw std::invalid_argument("Expected position startpos or position fen");
        size_t movesIndex = 2;
        if (t[1] == "fen") {
            if (t.size() < 8) throw std::invalid_argument("FEN needs six fields");
            number(t[6], 0, 32767); number(t[7], 1, 50000);
            movesIndex = 8;
        }
        if (t.size() > movesIndex && t[movesIndex] != "moves")
            throw std::invalid_argument("Expected moves after position");
    } else if (verb == "setoption") {
        auto value = std::find(t.begin(), t.end(), "value");
        if (t.size() < 3 || t[1] != "name") throw std::invalid_argument("Expected setoption name");
        std::string name;
        for (auto it = t.begin() + 2; it != value; ++it) name += (name.empty() ? "" : " ") + *it;
        name = Stockfish::UCIEngine::to_lower(name);
        if (name == "debug log file" || name == "evalfile" || name == "syzygypath" || name == "numapolicy")
            throw std::invalid_argument("File access and NUMA options are disabled in the embedded engine");
        if (name == "threads" || name == "hash" || name == "multipv") {
            if (value == t.end() || value + 1 == t.end() || value + 2 != t.end())
                throw std::invalid_argument("Missing or invalid option value");
            number(*(value + 1), 1, name == "threads" ? 32 : name == "hash" ? 256 : 16);
        }
    } else if (verb == "uci" || verb == "isready" || verb == "stop" || verb == "quit"
               || verb == "ucinewgame" || verb == "ponderhit") {
        if (t.size() != 1) throw std::invalid_argument("Unexpected command arguments");
    }
}

void run() noexcept {
    std::unique_ptr<Stockfish::UCIEngine> engine;
    try {
        static std::once_flag tables;
        std::call_once(tables, [] { Stockfish::Attacks::init(); Stockfish::Position::init(); });
        engine = std::make_unique<Stockfish::UCIEngine>(Stockfish::CommandLine(0, nullptr));
        Stockfish::Tune::init(engine->engine_options());
        engine->verify_engine();
        {
            std::lock_guard<std::mutex> lock(engineMutex);
            activeEngine = engine.get();
        }
        {
            std::lock_guard<std::mutex> lock(queueMutex);
            initialized = true; accepting = true; startupDone = true;
        }
        startupReady.notify_all();
        bool validPosition = true;
        while (!stopping) {
            std::string command;
            {
                std::unique_lock<std::mutex> lock(queueMutex);
                inputReady.wait(lock, [] { return stopping || !input.empty(); });
                if (stopping) break;
                command = std::move(input.front()); input.pop_front();
            }
            const auto t = tokens(command);
            if (t.empty()) continue;
            const auto& verb = t[0];
            bool positionTouched = false, startedSearch = false;
            try {
                validate(t);
                if (verb == "quit") { engine->stop_engine(); break; }
                if (verb == "go" || verb == "position" || verb == "setoption" || verb == "ucinewgame") {
                    if (searching) throw std::runtime_error("Stop and await bestmove before changing position/options or searching again");
                    engine->wait_engine();
                }
                if (verb == "go") {
                    if (!validPosition) throw std::runtime_error("Set a valid position before searching");
                    searching = true;
                    startedSearch = true;
                }
                positionTouched = verb == "position";
                if (verb == "go") {
                    std::lock_guard<std::mutex> lock(engineMutex);
                    if (stopping) break;
                    engine->dispatch(command);
                } else engine->dispatch(command);
                if (verb == "position") validPosition = true;
            } catch (const std::bad_alloc&) {
                error("Native allocation failed; reinitialize the engine session");
                sf_emit("info string error Native allocation failed; engine session closed");
                break;
            } catch (const std::exception& ex) {
                if (positionTouched) {
                    validPosition = false;
                    engine->dispatch("position startpos");
                }
                if (startedSearch) searching = false;
                error(ex.what()); emitLine("info string error " + std::string(ex.what()));
            }
        }
    } catch (const std::exception& ex) { error(ex.what()); }
      catch (...) { error("Unknown native engine failure"); }
    {
        std::lock_guard<std::mutex> lock(queueMutex);
        stopping = true; accepting = false;
    }
    outputSpace.notify_all();
    {
        std::lock_guard<std::mutex> lock(engineMutex);
        if (engine) engine->stop_engine();
        activeEngine = nullptr;
    }
    engine.reset();
    {
        std::lock_guard<std::mutex> lock(queueMutex);
        initialized = false; searching = false; startupDone = true;
    }
    startupReady.notify_all(); outputReady.notify_all();
}

void shutdown() {
    {
        std::lock_guard<std::mutex> lock(queueMutex);
        stopping = true; accepting = false; input.clear();
    }
    inputReady.notify_all(); outputSpace.notify_all(); outputReady.notify_all();
    {
        std::lock_guard<std::mutex> lock(engineMutex);
        if (activeEngine) activeEngine->stop_engine();
    }
    if (worker.joinable()) worker.join();
}
}

void sf_emit(const std::string& text) noexcept {
    try {
        std::istringstream lines(text);
        std::string line;
        while (std::getline(lines, line)) {
            if (!line.empty() && line.back() == '\r') line.pop_back();
            if (line.rfind("bestmove ", 0) == 0) searching = false;
            emitLine(line);
        }
    } catch (...) { error("Native output delivery failed"); }
}

extern "C" {
int32_t sf_initialize() {
    try {
        std::lock_guard<std::mutex> lifecycle(lifecycleMutex);
        if (initialized) { error("Engine already initialized"); return -1; }
        shutdown();
        {
            std::lock_guard<std::mutex> lock(queueMutex);
            input.clear(); output.clear(); stopping = false; startupDone = false; dropped = 0;
        }
        error("");
        worker = std::thread(run);
        std::unique_lock<std::mutex> lock(queueMutex);
        startupReady.wait(lock, [] { return startupDone; });
        return initialized ? 0 : -1;
    } catch (const std::exception& ex) { error(ex.what()); return -1; }
      catch (...) { error("Initialization failed"); return -1; }
}

int32_t sf_send_command(const char* command) {
    try {
        if (!command) throw std::invalid_argument("Null command");
        size_t length = 0;
        while (length <= MaxCommandBytes && command[length]) ++length;
        if (!length || length > MaxCommandBytes) throw std::invalid_argument("Command size must be 1..65535 bytes");
        std::string text(command, length);
        for (unsigned char c : text)
            if (c < 32 || c > 126) throw std::invalid_argument("Use a single ASCII UCI line without control characters");
        bool stop = false;
        {
            std::lock_guard<std::mutex> lock(queueMutex);
            if (!accepting || stopping) throw std::runtime_error("Engine is not accepting commands");
            const auto t = tokens(text);
            const bool control = t.size() == 1 && (t[0] == "stop" || t[0] == "quit");
            if (!control && input.size() >= MaxInput) throw std::runtime_error("Native input queue is full");
            if (!(t.size() == 1 && t[0] == "stop" && !input.empty() && input.back() == "stop"))
                input.push_back(text);
            stop = control;
            if (control && t[0] == "quit") accepting = false;
        }
        if (stop) {
            std::lock_guard<std::mutex> lock(engineMutex);
            if (activeEngine) activeEngine->stop_engine();
        }
        inputReady.notify_one();
        return 0;
    } catch (const std::exception& ex) { error(ex.what()); return -1; }
      catch (...) { error("Command submission failed"); return -1; }
}

int32_t sf_read_line(char* buffer, int32_t capacity, int32_t* required, int32_t timeoutMs) {
    try {
        if (!required || capacity < 0 || timeoutMs < 0 || (capacity > 0 && !buffer)) return -3;
        *required = 0;
        std::unique_lock<std::mutex> lock(queueMutex);
        if (!outputReady.wait_for(lock, std::chrono::milliseconds(timeoutMs), [] { return stopping || !output.empty(); })) return 0;
        if (output.empty()) return -1;
        *required = static_cast<int32_t>(output.front().size() + 1);
        if (capacity < *required) return -2;
        std::memcpy(buffer, output.front().c_str(), *required);
        output.pop_front();
        lock.unlock(); outputSpace.notify_all();
        return 1;
    } catch (...) { error("Response read failed"); return -3; }
}

int32_t sf_is_initialized() { return initialized ? 1 : 0; }
int32_t sf_get_last_error(char* buffer, int32_t capacity) {
    try {
        std::lock_guard<std::mutex> lock(errorMutex);
        const auto required = static_cast<int32_t>(lastError.size() + 1);
        if (buffer && capacity >= required) std::memcpy(buffer, lastError.c_str(), required);
        return required;
    } catch (...) { return -1; }
}
int32_t sf_shutdown() {
    try { std::lock_guard<std::mutex> lifecycle(lifecycleMutex); shutdown(); return 0; }
    catch (const std::exception& ex) { error(ex.what()); return -1; }
    catch (...) { error("Shutdown failed"); return -1; }
}
int32_t sf_abi_version() { return 1; }
int32_t sf_output_dropped() { return dropped.load(); }
}
