#pragma once
#include <stdint.h>
#ifdef _WIN32
#define SF_API __declspec(dllexport)
#else
#define SF_API __attribute__((visibility("default")))
#endif
#ifdef __cplusplus
extern "C" {
#endif
SF_API int32_t sf_initialize(void);
SF_API int32_t sf_send_command(const char* utf8_command);
SF_API int32_t sf_read_line(char* buffer, int32_t capacity, int32_t* required, int32_t timeout_ms);
SF_API int32_t sf_is_initialized(void);
SF_API int32_t sf_get_last_error(char* buffer, int32_t capacity);
SF_API int32_t sf_shutdown(void);
SF_API int32_t sf_abi_version(void);
SF_API int32_t sf_output_dropped(void);
#ifdef __cplusplus
}
#endif
