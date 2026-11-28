/*
 * icu_win7.c - Lightweight Windows 7 SP1 x64 replacement for Win10+ icu.dll
 * Used by FirebaseCppApp-13_9_0.dll & FirebaseCppRemoteConfig.dll
 * Exports:
 *   - u_errorName
 *   - ucal_getTimeZoneIDForWindowsID
 */

#include <stdint.h>
#include <stddef.h>

#ifdef __MINGW32__
#  define ICU_API __declspec(dllexport)
#  define ICU_IMP __declspec(dllimport) __stdcall
#else
#  define ICU_API __attribute__((ms_abi, visibility("default"), used))
#  define ICU_IMP __attribute__((ms_abi))
#endif

#define U_STRING_NOT_TERMINATED_WARNING (-124)
#define U_ZERO_ERROR                    0
#define U_ILLEGAL_ARGUMENT_ERROR        1
#define U_BUFFER_OVERFLOW_ERROR         15

typedef struct {
    const char *win_id;
    const char *iana_id;
} TZ_MAP_ENTRY;

static const TZ_MAP_ENTRY g_tz_map[] = {
    { "UTC",                           "Etc/UTC" },
    { "Egypt Standard Time",           "Africa/Cairo" },
    { "GMT Standard Time",             "Europe/London" },
    { "Greenwich Standard Time",       "Atlantic/Reykjavik" },
    { "W. Europe Standard Time",       "Europe/Berlin" },
    { "Central Europe Standard Time",  "Europe/Budapest" },
    { "Central European Standard Time","Europe/Warsaw" },
    { "Romance Standard Time",         "Europe/Paris" },
    { "E. Europe Standard Time",       "Europe/Chisinau" },
    { "FLE Standard Time",             "Europe/Kiev" },
    { "GTB Standard Time",             "Europe/Bucharest" },
    { "Turkey Standard Time",          "Europe/Istanbul" },
    { "Russian Standard Time",         "Europe/Moscow" },
    { "Israel Standard Time",          "Asia/Jerusalem" },
    { "Arabic Standard Time",          "Asia/Baghdad" },
    { "Arab Standard Time",            "Asia/Riyadh" },
    { "Arabian Standard Time",         "Asia/Dubai" },
    { "Iran Standard Time",            "Asia/Tehran" },
    { "Pakistan Standard Time",        "Asia/Karachi" },
    { "India Standard Time",           "Asia/Kolkata" },
    { "Bangladesh Standard Time",      "Asia/Dhaka" },
    { "SE Asia Standard Time",         "Asia/Bangkok" },
    { "Singapore Standard Time",       "Asia/Singapore" },
    { "China Standard Time",           "Asia/Shanghai" },
    { "Taipei Standard Time",          "Asia/Taipei" },
    { "Korea Standard Time",           "Asia/Seoul" },
    { "Tokyo Standard Time",           "Asia/Tokyo" },
    { "AUS Eastern Standard Time",     "Australia/Sydney" },
    { "New Zealand Standard Time",     "Pacific/Auckland" },
    { "Eastern Standard Time",         "America/New_York" },
    { "Central Standard Time",         "America/Chicago" },
    { "Mountain Standard Time",        "America/Denver" },
    { "US Mountain Standard Time",     "America/Phoenix" },
    { "Pacific Standard Time",         "America/Los_Angeles" },
    { "Alaskan Standard Time",         "America/Anchorage" },
    { "Hawaiian Standard Time",        "Pacific/Honolulu" },
    { "Atlantic Standard Time",        "America/Halifax" },
    { "SA Pacific Standard Time",      "America/Bogota" },
    { "E. South America Standard Time","America/Sao_Paulo" },
    { "Argentina Standard Time",       "America/Buenos_Aires" },
    { "South Africa Standard Time",    "Africa/Johannesburg" },
    { "W. Central Africa Standard Time","Africa/Lagos" },
    { "E. Africa Standard Time",       "Africa/Nairobi" }
};

static int ascii_len(const char *s) {
    int n = 0;
    while (s[n]) ++n;
    return n;
}

static int u16_eq_ascii_ci(const uint16_t *u16, int32_t u16_len, const char *asc) {
    int32_t i = 0;
    for (; asc[i] != '\0'; ++i) {
        if (i >= u16_len) return 0;
        uint16_t c1 = u16[i];
        uint16_t c2 = (uint8_t)asc[i];
        if (c1 >= 'A' && c1 <= 'Z') c1 = (uint16_t)(c1 + 32);
        if (c2 >= 'A' && c2 <= 'Z') c2 = (uint16_t)(c2 + 32);
        if (c1 != c2) return 0;
    }
    return i == u16_len;
}

ICU_API const char * u_errorName(int32_t code) {
    switch (code) {
        case U_ZERO_ERROR:                    return "U_ZERO_ERROR";
        case U_ILLEGAL_ARGUMENT_ERROR:        return "U_ILLEGAL_ARGUMENT_ERROR";
        case U_BUFFER_OVERFLOW_ERROR:         return "U_BUFFER_OVERFLOW_ERROR";
        case U_STRING_NOT_TERMINATED_WARNING: return "U_STRING_NOT_TERMINATED_WARNING";
        default:
            return (code < 0) ? "U_WARNING" : "U_STANDARD_ERROR";
    }
}

int32_t ICU_API ucal_getTimeZoneIDForWindowsID(
    const uint16_t *winid,
    int32_t         len,
    const uint16_t *region,
    uint16_t       *id,
    int32_t         idCapacity,
    int32_t        *status)
{
    (void)region;
    if (!status || *status > 0) {
        return 0;
    }
    if (!winid || idCapacity < 0 || (idCapacity > 0 && !id)) {
        *status = U_ILLEGAL_ARGUMENT_ERROR;
        return 0;
    }

    if (len < 0) {
        len = 0;
        while (winid[len] != 0) ++len;
    }

    const char *iana = "Etc/UTC";
    if (len > 0) {
        size_t count = sizeof(g_tz_map) / sizeof(g_tz_map[0]);
        for (size_t i = 0; i < count; ++i) {
            if (u16_eq_ascii_ci(winid, len, g_tz_map[i].win_id)) {
                iana = g_tz_map[i].iana_id;
                break;
            }
        }
    }

    int32_t out_len = ascii_len(iana);
    if (id && idCapacity > 0) {
        int32_t copy_len = (out_len < idCapacity) ? out_len : idCapacity;
        for (int32_t i = 0; i < copy_len; ++i) {
            id[i] = (uint8_t)iana[i];
        }
        if (out_len < idCapacity) {
            id[out_len] = 0;
        }
    }

    if (out_len > idCapacity) {
        *status = U_BUFFER_OVERFLOW_ERROR;
    } else if (out_len == idCapacity) {
        *status = U_STRING_NOT_TERMINATED_WARNING;
    } else {
        *status = U_ZERO_ERROR;
    }
    return out_len;
}

#ifdef __MINGW32__
ICU_IMP int32_t DisableThreadLibraryCalls(void *hLibModule);
#else
__attribute__((visibility("hidden"))) extern void *__imp_DisableThreadLibraryCalls;
typedef int32_t (ICU_IMP *pfn_DisableThreadLibraryCalls)(void *);
#endif

int32_t ICU_API DllMain(void *hinstDLL, uint32_t fdwReason, void *lpvReserved) {
    (void)lpvReserved;
    if (fdwReason == 1) {
#ifdef __MINGW32__
        DisableThreadLibraryCalls(hinstDLL);
#else
        ((pfn_DisableThreadLibraryCalls)__imp_DisableThreadLibraryCalls)(hinstDLL);
#endif
    }
    return 1;
}
