#pragma once
#include <sstream>
#include <string>

void sf_emit(const std::string& text) noexcept;

class BridgeStream : public std::ostringstream {
public:
    ~BridgeStream() noexcept { try { sf_emit(str()); } catch (...) {} }
};
