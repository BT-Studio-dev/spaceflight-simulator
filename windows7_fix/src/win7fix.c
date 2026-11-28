/*
 * win7fix.c - Hybrid Windows 7 / 10 / 11 (x64) Compatibility & DPI Runtime
 * Target: Spaceflight Simulator 1.6.00.16 (Unity 6000.1.17f1, 64-bit / x64)
 *
 * Implements the 20 Windows 8 / 8.1 / 10+ APIs statically imported by
 * UnityPlayer.dll (6000.1.17f1) and UnityCrashHandler64.exe:
 *   - On Windows 10 / Windows 11 (and 8.1) x64: dynamically forwards to native
 *     OS exports (USER32!AdjustWindowRectExForDpi for Per-Monitor V2 DPI mouse
 *     precision, DXGI!CreateDXGIFactory2 for Flip-Model / 144Hz+ / High-Perf GPU
 *     selection on modern GPUs, KERNELBASE!WaitOnAddress kernel futexes, and
 *     COMBASE WinRT services).
 *   - On Windows 7 SP1 x64 (Build 7601): provides zero-allocation SRWLOCK +
 *     CONDITION_VARIABLE futexes, exact AdjustWindowRectEx client-rect sizing
 *     (preserving 1:1 mouse X/Y coordinates at 100%/125%/150% DPI), DXGI 1.1 /
 *     1.0 fallback (including WARP & non-KB2670838 installations), and WinRT
 *     HSTRING / COM shims.
 */

#include <stdint.h>
#include <stddef.h>

#ifdef __MINGW32__
#  define W7_API __declspec(dllexport) __stdcall
#  define W7_IMP __declspec(dllimport) __stdcall
#else
#  define W7_API __attribute__((ms_abi, visibility("hidden"), used))
#  define W7_IMP __attribute__((ms_abi))
#endif

typedef int32_t  BOOL_W;
typedef int32_t  HRESULT_W;
typedef uint32_t DWORD_W;
typedef uint32_t UINT_W;
typedef int32_t  LONG_W;
typedef uint32_t ULONG_W;
typedef uint16_t WCHAR_W;
typedef uint64_t ULONGLONG_W;
typedef size_t   SIZE_T_W;
typedef void    *HANDLE_W;
typedef void    *PVOID_W;

#define TRUE_W  1
#define FALSE_W 0

#define S_OK_W                        ((HRESULT_W)0x00000000L)
#define E_NOTIMPL_W                   ((HRESULT_W)0x80004001L)
#define E_NOINTERFACE_W               ((HRESULT_W)0x80004002L)
#define E_POINTER_W                   ((HRESULT_W)0x80004003L)
#define E_FAIL_W                      ((HRESULT_W)0x80004005L)
#define E_OUTOFMEMORY_W               ((HRESULT_W)0x8007000EL)
#define E_INVALIDARG_W                ((HRESULT_W)0x80070057L)
#define E_STRING_NOT_NULL_TERMINATED_W ((HRESULT_W)0x80000017L)
#define REGDB_E_CLASSNOTREG_W         ((HRESULT_W)0x80040154L)

#define ERROR_INVALID_PARAMETER_W     87U
#define ERROR_TIMEOUT_W               1460U
#define INFINITE_W                    0xFFFFFFFFU
#define WSAEINVAL_W                   10022
#define COINIT_MULTITHREADED_W        0x0U
#define COINIT_APARTMENTTHREADED_W    0x2U

typedef struct { void *Ptr; } SRWLOCK_W;
typedef struct { void *Ptr; } CONDITION_VARIABLE_W;
typedef struct { uint32_t dwLowDateTime; uint32_t dwHighDateTime; } FILETIME_W;
typedef struct { int32_t left, top, right, bottom; } RECT_W;
typedef struct { uint32_t Data1; uint16_t Data2, Data3; uint8_t Data4[8]; } GUID_W;

/* Exact Microsoft x64 HSTRING_HEADER (24 bytes) */
#define WRHF_STRING_REFERENCE 0x1U

typedef struct _HSTRING_HEADER_W {
    ULONG_W        Flags;
    ULONG_W        Length;
    ULONG_W        Padding1;
    ULONG_W        Padding2;
    const WCHAR_W *StringRef;
} HSTRING_HEADER_W, *HSTRING_W;

typedef struct _HSTRING_ALLOC_W {
    HSTRING_HEADER_W Header;
    volatile LONG_W  RefCount;
    WCHAR_W          Data[1];
} HSTRING_ALLOC_W;

/* Imports from Windows 7 SP1 system DLLs */
#ifdef __MINGW32__
W7_IMP void        AcquireSRWLockExclusive(SRWLOCK_W *SRWLock);
W7_IMP void        ReleaseSRWLockExclusive(SRWLOCK_W *SRWLock);
W7_IMP BOOL_W      SleepConditionVariableSRW(CONDITION_VARIABLE_W *ConditionVariable, SRWLOCK_W *SRWLock, DWORD_W dwMilliseconds, ULONG_W Flags);
W7_IMP void        WakeConditionVariable(CONDITION_VARIABLE_W *ConditionVariable);
W7_IMP ULONGLONG_W GetTickCount64(void);
W7_IMP void        GetSystemTimeAsFileTime(FILETIME_W *lpSystemTimeAsFileTime);
W7_IMP DWORD_W     GetLastError(void);
W7_IMP void        SetLastError(DWORD_W dwErrCode);
W7_IMP HANDLE_W    GetProcessHeap(void);
W7_IMP PVOID_W     HeapAlloc(HANDLE_W hHeap, DWORD_W dwFlags, SIZE_T_W dwBytes);
W7_IMP BOOL_W      HeapFree(HANDLE_W hHeap, DWORD_W dwFlags, PVOID_W lpMem);
W7_IMP int32_t     CompareStringOrdinal(const WCHAR_W *lpString1, int32_t cchCount1, const WCHAR_W *lpString2, int32_t cchCount2, BOOL_W bIgnoreCase);
W7_IMP HANDLE_W    GetModuleHandleW(const WCHAR_W *lpModuleName);
W7_IMP HANDLE_W    LoadLibraryW(const WCHAR_W *lpLibFileName);
W7_IMP PVOID_W     GetProcAddress(HANDLE_W hModule, const char *lpProcName);
W7_IMP BOOL_W      DisableThreadLibraryCalls(HANDLE_W hLibModule);

W7_IMP BOOL_W      AdjustWindowRectEx(RECT_W *lpRect, DWORD_W dwStyle, BOOL_W bMenu, DWORD_W dwExStyle);
W7_IMP HANDLE_W    GetDC(HANDLE_W hWnd);
W7_IMP int32_t     ReleaseDC(HANDLE_W hWnd, HANDLE_W hDC);
W7_IMP int32_t     GetDeviceCaps(HANDLE_W hdc, int32_t index);

W7_IMP HRESULT_W   CoInitializeEx(PVOID_W pvReserved, DWORD_W dwCoInit);
W7_IMP void        CoUninitialize(void);

#define CALL_IMP(fn, ...) fn(__VA_ARGS__)
#define CALL_IMP0(fn)     fn()
#else
#define W7_HID __attribute__((visibility("hidden")))
W7_HID extern void *__imp_AcquireSRWLockExclusive;
W7_HID extern void *__imp_ReleaseSRWLockExclusive;
W7_HID extern void *__imp_SleepConditionVariableSRW;
W7_HID extern void *__imp_WakeConditionVariable;
W7_HID extern void *__imp_GetTickCount64;
W7_HID extern void *__imp_GetSystemTimeAsFileTime;
W7_HID extern void *__imp_GetLastError;
W7_HID extern void *__imp_SetLastError;
W7_HID extern void *__imp_GetProcessHeap;
W7_HID extern void *__imp_HeapAlloc;
W7_HID extern void *__imp_HeapFree;
W7_HID extern void *__imp_CompareStringOrdinal;
W7_HID extern void *__imp_GetModuleHandleW;
W7_HID extern void *__imp_LoadLibraryW;
W7_HID extern void *__imp_GetProcAddress;
W7_HID extern void *__imp_DisableThreadLibraryCalls;

W7_HID extern void *__imp_AdjustWindowRectEx;
W7_HID extern void *__imp_GetDC;
W7_HID extern void *__imp_ReleaseDC;
W7_HID extern void *__imp_GetDeviceCaps;

W7_HID extern void *__imp_CoInitializeEx;
W7_HID extern void *__imp_CoUninitialize;

typedef void        (W7_IMP *pfn_AcquireSRWLockExclusive)(SRWLOCK_W *);
typedef void        (W7_IMP *pfn_ReleaseSRWLockExclusive)(SRWLOCK_W *);
typedef BOOL_W      (W7_IMP *pfn_SleepConditionVariableSRW)(CONDITION_VARIABLE_W *, SRWLOCK_W *, DWORD_W, ULONG_W);
typedef void        (W7_IMP *pfn_WakeConditionVariable)(CONDITION_VARIABLE_W *);
typedef ULONGLONG_W (W7_IMP *pfn_GetTickCount64)(void);
typedef void        (W7_IMP *pfn_GetSystemTimeAsFileTime)(FILETIME_W *);
typedef DWORD_W     (W7_IMP *pfn_GetLastError)(void);
typedef void        (W7_IMP *pfn_SetLastError)(DWORD_W);
typedef HANDLE_W    (W7_IMP *pfn_GetProcessHeap)(void);
typedef PVOID_W     (W7_IMP *pfn_HeapAlloc)(HANDLE_W, DWORD_W, SIZE_T_W);
typedef BOOL_W      (W7_IMP *pfn_HeapFree)(HANDLE_W, DWORD_W, PVOID_W);
typedef int32_t     (W7_IMP *pfn_CompareStringOrdinal)(const WCHAR_W *, int32_t, const WCHAR_W *, int32_t, BOOL_W);
typedef HANDLE_W    (W7_IMP *pfn_GetModuleHandleW)(const WCHAR_W *);
typedef HANDLE_W    (W7_IMP *pfn_LoadLibraryW)(const WCHAR_W *);
typedef PVOID_W     (W7_IMP *pfn_GetProcAddress)(HANDLE_W, const char *);
typedef BOOL_W      (W7_IMP *pfn_DisableThreadLibraryCalls)(HANDLE_W);

typedef BOOL_W      (W7_IMP *pfn_AdjustWindowRectEx)(RECT_W *, DWORD_W, BOOL_W, DWORD_W);
typedef HANDLE_W    (W7_IMP *pfn_GetDC)(HANDLE_W);
typedef int32_t     (W7_IMP *pfn_ReleaseDC)(HANDLE_W, HANDLE_W);
typedef int32_t     (W7_IMP *pfn_GetDeviceCaps)(HANDLE_W, int32_t);

typedef HRESULT_W   (W7_IMP *pfn_CoInitializeEx)(PVOID_W, DWORD_W);
typedef void        (W7_IMP *pfn_CoUninitialize)(void);

#define CALL_IMP(fn, ...) ((pfn_##fn)__imp_##fn)(__VA_ARGS__)
#define CALL_IMP0(fn)     ((pfn_##fn)__imp_##fn)()
#endif

/* =========================================================================
 * Native Windows 10 / 11 Dynamic OS Resolver
 * Resolves native OS APIs once (outside DllMain loader lock) so Windows 10
 * and Windows 11 x64 use 100% native OS implementations while Windows 7 SP1
 * x64 seamlessly uses the fallback shims below.
 * ========================================================================= */

typedef BOOL_W    (W7_IMP *pfn_WaitOnAddress_t)(volatile void *, PVOID_W, SIZE_T_W, DWORD_W);
typedef void      (W7_IMP *pfn_WakeByAddress_t)(PVOID_W);
typedef void      (W7_IMP *pfn_GetSysTimePrecise_t)(FILETIME_W *);
typedef HRESULT_W (W7_IMP *pfn_SetThreadDesc_t)(HANDLE_W, const WCHAR_W *);
typedef BOOL_W    (W7_IMP *pfn_AdjustRectDpi_t)(RECT_W *, DWORD_W, BOOL_W, DWORD_W, UINT_W);
typedef HRESULT_W (W7_IMP *pfn_CreateDXGIFactory2_t)(UINT_W, const GUID_W *, void **);
typedef HRESULT_W (W7_IMP *pfn_CreateDXGIFactory1_t)(const GUID_W *, void **);
typedef HRESULT_W (W7_IMP *pfn_D3D11On12_t)(void *, UINT_W, const void *, UINT_W, void * const *, UINT_W, UINT_W, void **, void **, void *);

typedef HRESULT_W (W7_IMP *pfn_RoInitialize_t)(int32_t);
typedef void      (W7_IMP *pfn_RoUninitialize_t)(void);
typedef HRESULT_W (W7_IMP *pfn_RoGetActivationFactory_t)(HSTRING_W, const GUID_W *, void **);
typedef HRESULT_W (W7_IMP *pfn_RoActivateInstance_t)(HSTRING_W, void **);
typedef HRESULT_W (W7_IMP *pfn_RoGetAgileReference_t)(int32_t, const GUID_W *, void *, void **);

static volatile int32_t                  g_os_probed = 0;
static volatile pfn_WaitOnAddress_t      g_native_WaitOnAddress = NULL;
static volatile pfn_WakeByAddress_t      g_native_WakeSingle    = NULL;
static volatile pfn_WakeByAddress_t      g_native_WakeAll       = NULL;
static volatile pfn_GetSysTimePrecise_t  g_native_PreciseTime   = NULL;
static volatile pfn_SetThreadDesc_t      g_native_SetThreadDesc = NULL;
static volatile pfn_AdjustRectDpi_t      g_native_AdjustRectDpi = NULL;

static const WCHAR_W g_w_kernelbase[] = { 'k','e','r','n','e','l','b','a','s','e','.','d','l','l',0 };
static const WCHAR_W g_w_kernel32[]   = { 'k','e','r','n','e','l','3','2','.','d','l','l',0 };
static const WCHAR_W g_w_user32[]     = { 'u','s','e','r','3','2','.','d','l','l',0 };
static const WCHAR_W g_w_combase[]    = { 'c','o','m','b','a','s','e','.','d','l','l',0 };
static const WCHAR_W g_w_dxgi[]       = { 'd','x','g','i','.','d','l','l',0 };
static const WCHAR_W g_w_d3d11[]      = { 'd','3','d','1','1','.','d','l','l',0 };

static void ensure_core_os_probed(void) {
    if (__atomic_load_n(&g_os_probed, __ATOMIC_ACQUIRE) != 0) {
        return;
    }

    HANDLE_W hKB = CALL_IMP(GetModuleHandleW, g_w_kernelbase);
    if (!hKB) {
        hKB = CALL_IMP(GetModuleHandleW, g_w_kernel32);
    }
    if (hKB) {
        pfn_WaitOnAddress_t fnW = (pfn_WaitOnAddress_t)CALL_IMP(GetProcAddress, hKB, "WaitOnAddress");
        pfn_WakeByAddress_t fnS = (pfn_WakeByAddress_t)CALL_IMP(GetProcAddress, hKB, "WakeByAddressSingle");
        pfn_WakeByAddress_t fnA = (pfn_WakeByAddress_t)CALL_IMP(GetProcAddress, hKB, "WakeByAddressAll");
        if (fnW && fnS && fnA) {
            g_native_WakeSingle    = fnS;
            g_native_WakeAll       = fnA;
            g_native_WaitOnAddress = fnW;
        }
        g_native_PreciseTime   = (pfn_GetSysTimePrecise_t)CALL_IMP(GetProcAddress, hKB, "GetSystemTimePreciseAsFileTime");
        g_native_SetThreadDesc = (pfn_SetThreadDesc_t)CALL_IMP(GetProcAddress, hKB, "SetThreadDescription");
    }

    HANDLE_W hU32 = CALL_IMP(GetModuleHandleW, g_w_user32);
    if (hU32) {
        g_native_AdjustRectDpi = (pfn_AdjustRectDpi_t)CALL_IMP(GetProcAddress, hU32, "AdjustWindowRectExForDpi");
    }

    __atomic_store_n(&g_os_probed, 1, __ATOMIC_RELEASE);
}

/* =========================================================================
 * 1. WaitOnAddress / WakeByAddressSingle / WakeByAddressAll
 *    Windows 10/11: Native kernelbase.dll futexes.
 *    Windows 7 SP1: 256-bucket SRWLOCK + stack CONDITION_VARIABLE FIFO queue.
 * ========================================================================= */

typedef struct _WAIT_NODE {
    volatile void       *addr;
    CONDITION_VARIABLE_W cv;
    struct _WAIT_NODE   *prev;
    struct _WAIT_NODE   *next;
    BOOL_W               linked;
    BOOL_W               woken;
} WAIT_NODE;

typedef struct __attribute__((aligned(64))) _WAIT_BUCKET {
    SRWLOCK_W  lock;
    WAIT_NODE *head;
    WAIT_NODE *tail;
} WAIT_BUCKET;

static WAIT_BUCKET g_wait_buckets[256];

static inline WAIT_BUCKET *get_wait_bucket(const volatile void *addr) {
    uintptr_t v = (uintptr_t)addr;
    uint32_t h = (uint32_t)((v >> 3) ^ (v >> 11) ^ (v >> 19));
    return &g_wait_buckets[h & 255U];
}

static inline BOOL_W addr_equals(const volatile void *addr, const void *cmp, SIZE_T_W sz) {
    switch (sz) {
        case 1: return *(const volatile uint8_t  *)addr == *(const uint8_t  *)cmp;
        case 2: return *(const volatile uint16_t *)addr == *(const uint16_t *)cmp;
        case 4: return *(const volatile uint32_t *)addr == *(const uint32_t *)cmp;
        case 8: return *(const volatile uint64_t *)addr == *(const uint64_t *)cmp;
        default: return FALSE_W;
    }
}

static inline void bucket_unlink(WAIT_BUCKET *b, WAIT_NODE *n) {
    if (!n->linked) return;
    if (n->prev) n->prev->next = n->next;
    else         b->head = n->next;
    if (n->next) n->next->prev = n->prev;
    else         b->tail = n->prev;
    n->prev = NULL;
    n->next = NULL;
    n->linked = FALSE_W;
}

BOOL_W W7_API WaitOnAddress(
    volatile void *Address,
    PVOID_W        CompareAddress,
    SIZE_T_W       AddressSize,
    DWORD_W        dwMilliseconds)
{
    ensure_core_os_probed();
    pfn_WaitOnAddress_t fnNative = g_native_WaitOnAddress;
    if (fnNative) {
        return fnNative(Address, CompareAddress, AddressSize, dwMilliseconds);
    }

    if (!Address || !CompareAddress ||
        (AddressSize != 1 && AddressSize != 2 && AddressSize != 4 && AddressSize != 8)) {
        CALL_IMP(SetLastError, ERROR_INVALID_PARAMETER_W);
        return FALSE_W;
    }

    WAIT_BUCKET *b = get_wait_bucket(Address);
    CALL_IMP(AcquireSRWLockExclusive, &b->lock);

    if (!addr_equals(Address, CompareAddress, AddressSize)) {
        CALL_IMP(ReleaseSRWLockExclusive, &b->lock);
        return TRUE_W;
    }

    if (dwMilliseconds == 0) {
        CALL_IMP(ReleaseSRWLockExclusive, &b->lock);
        CALL_IMP(SetLastError, ERROR_TIMEOUT_W);
        return FALSE_W;
    }

    WAIT_NODE node;
    node.addr   = Address;
    node.cv.Ptr = NULL;
    node.prev   = b->tail;
    node.next   = NULL;
    node.linked = TRUE_W;
    node.woken  = FALSE_W;

    if (b->tail) b->tail->next = &node;
    else         b->head = &node;
    b->tail = &node;

    ULONGLONG_W deadline = 0;
    if (dwMilliseconds != INFINITE_W) {
        deadline = CALL_IMP0(GetTickCount64) + (ULONGLONG_W)dwMilliseconds;
    }

    BOOL_W ok = TRUE_W;
    while (!node.woken) {
        DWORD_W wait_ms = INFINITE_W;
        if (dwMilliseconds != INFINITE_W) {
            ULONGLONG_W now = CALL_IMP0(GetTickCount64);
            if (now >= deadline) {
                ok = addr_equals(Address, CompareAddress, AddressSize) ? FALSE_W : TRUE_W;
                break;
            }
            ULONGLONG_W rem = deadline - now;
            wait_ms = (rem > 0x7FFFFFFFULL) ? 0x7FFFFFFFU : (DWORD_W)rem;
        }

        BOOL_W slept = CALL_IMP(SleepConditionVariableSRW, &node.cv, &b->lock, wait_ms, 0);
        if (node.woken || !addr_equals(Address, CompareAddress, AddressSize)) {
            ok = TRUE_W;
            break;
        }
        if (!slept && CALL_IMP0(GetLastError) == ERROR_TIMEOUT_W && dwMilliseconds != INFINITE_W) {
            ULONGLONG_W now = CALL_IMP0(GetTickCount64);
            if (now >= deadline) {
                ok = FALSE_W;
                break;
            }
        }
    }

    bucket_unlink(b, &node);
    CALL_IMP(ReleaseSRWLockExclusive, &b->lock);

    if (!ok) {
        CALL_IMP(SetLastError, ERROR_TIMEOUT_W);
    }
    return ok;
}

void W7_API WakeByAddressSingle(PVOID_W Address) {
    ensure_core_os_probed();
    pfn_WakeByAddress_t fnNative = g_native_WakeSingle;
    if (fnNative) {
        fnNative(Address);
        return;
    }

    if (!Address) return;
    WAIT_BUCKET *b = get_wait_bucket(Address);
    CALL_IMP(AcquireSRWLockExclusive, &b->lock);
    for (WAIT_NODE *n = b->head; n != NULL; n = n->next) {
        if (n->addr == Address && !n->woken) {
            n->woken = TRUE_W;
            bucket_unlink(b, n);
            CALL_IMP(WakeConditionVariable, &n->cv);
            break;
        }
    }
    CALL_IMP(ReleaseSRWLockExclusive, &b->lock);
}

void W7_API WakeByAddressAll(PVOID_W Address) {
    ensure_core_os_probed();
    pfn_WakeByAddress_t fnNative = g_native_WakeAll;
    if (fnNative) {
        fnNative(Address);
        return;
    }

    if (!Address) return;
    WAIT_BUCKET *b = get_wait_bucket(Address);
    CALL_IMP(AcquireSRWLockExclusive, &b->lock);
    WAIT_NODE *n = b->head;
    while (n != NULL) {
        WAIT_NODE *next = n->next;
        if (n->addr == Address && !n->woken) {
            n->woken = TRUE_W;
            bucket_unlink(b, n);
            CALL_IMP(WakeConditionVariable, &n->cv);
        }
        n = next;
    }
    CALL_IMP(ReleaseSRWLockExclusive, &b->lock);
}

/* =========================================================================
 * 2. WinRT Runtime Initialization & Activation
 *    Windows 10/11: Forwards to native combase.dll when available.
 *    Windows 7 SP1: CoInitializeEx + clean REGDB_E_CLASSNOTREG fallback.
 * ========================================================================= */

static volatile int32_t                        g_combase_probed = 0;
static volatile pfn_RoInitialize_t             g_native_RoInit  = NULL;
static volatile pfn_RoUninitialize_t           g_native_RoUninit = NULL;
static volatile pfn_RoGetActivationFactory_t   g_native_RoFactory = NULL;
static volatile pfn_RoActivateInstance_t       g_native_RoActivate = NULL;
static volatile pfn_RoGetAgileReference_t      g_native_RoAgile = NULL;

static void ensure_combase_probed(void) {
    if (__atomic_load_n(&g_combase_probed, __ATOMIC_ACQUIRE) != 0) {
        return;
    }
    HANDLE_W hCB = CALL_IMP(GetModuleHandleW, g_w_combase);
    if (!hCB) {
        hCB = CALL_IMP(LoadLibraryW, g_w_combase);
    }
    if (hCB) {
        g_native_RoInit     = (pfn_RoInitialize_t)CALL_IMP(GetProcAddress, hCB, "RoInitialize");
        g_native_RoUninit   = (pfn_RoUninitialize_t)CALL_IMP(GetProcAddress, hCB, "RoUninitialize");
        g_native_RoFactory  = (pfn_RoGetActivationFactory_t)CALL_IMP(GetProcAddress, hCB, "RoGetActivationFactory");
        g_native_RoActivate = (pfn_RoActivateInstance_t)CALL_IMP(GetProcAddress, hCB, "RoActivateInstance");
        g_native_RoAgile    = (pfn_RoGetAgileReference_t)CALL_IMP(GetProcAddress, hCB, "RoGetAgileReference");
    }
    __atomic_store_n(&g_combase_probed, 1, __ATOMIC_RELEASE);
}

HRESULT_W W7_API RoInitialize(int32_t initType) {
    ensure_combase_probed();
    if (g_native_RoInit) {
        return g_native_RoInit(initType);
    }
    if (initType == 0) {
        return CALL_IMP(CoInitializeEx, NULL, COINIT_APARTMENTTHREADED_W);
    }
    if (initType == 1) {
        return CALL_IMP(CoInitializeEx, NULL, COINIT_MULTITHREADED_W);
    }
    return E_INVALIDARG_W;
}

void W7_API RoUninitialize(void) {
    ensure_combase_probed();
    if (g_native_RoUninit) {
        g_native_RoUninit();
        return;
    }
    CALL_IMP0(CoUninitialize);
}

HRESULT_W W7_API RoGetActivationFactory(HSTRING_W activatableClassId, const GUID_W *iid, void **factory) {
    ensure_combase_probed();
    if (g_native_RoFactory) {
        return g_native_RoFactory(activatableClassId, iid, factory);
    }
    if (factory) *factory = NULL;
    return REGDB_E_CLASSNOTREG_W;
}

HRESULT_W W7_API RoActivateInstance(HSTRING_W activatableClassId, void **instance) {
    ensure_combase_probed();
    if (g_native_RoActivate) {
        return g_native_RoActivate(activatableClassId, instance);
    }
    if (instance) *instance = NULL;
    return REGDB_E_CLASSNOTREG_W;
}

HRESULT_W W7_API RoGetAgileReference(int32_t options, const GUID_W *riid, void *pUnk, void **ppAgileReference) {
    ensure_combase_probed();
    if (g_native_RoAgile) {
        return g_native_RoAgile(options, riid, pUnk, ppAgileReference);
    }
    if (ppAgileReference) *ppAgileReference = NULL;
    return E_NOINTERFACE_W;
}

/* =========================================================================
 * 3. WinRT HSTRING APIs
 *    Exact binary-compatible Microsoft x64 HSTRING_HEADER layout (works
 *    identically with both combase.dll on Win10/11 and Win7 fallback).
 * ========================================================================= */

typedef HRESULT_W      (W7_IMP *pfn_WinCreateStr_t)(const WCHAR_W *, UINT_W, HSTRING_W *);
typedef HRESULT_W      (W7_IMP *pfn_WinCreateStrRef_t)(const WCHAR_W *, UINT_W, HSTRING_HEADER_W *, HSTRING_W *);
typedef HRESULT_W      (W7_IMP *pfn_WinDeleteStr_t)(HSTRING_W);
typedef HRESULT_W      (W7_IMP *pfn_WinDupStr_t)(HSTRING_W, HSTRING_W *);
typedef const WCHAR_W *(W7_IMP *pfn_WinGetRawBuf_t)(HSTRING_W, UINT_W *);
typedef HRESULT_W      (W7_IMP *pfn_WinCmpStrOrd_t)(HSTRING_W, HSTRING_W, int32_t *);

static volatile int32_t               g_hstr_probed = 0;
static volatile pfn_WinCreateStr_t    g_native_WinCreateStr    = NULL;
static volatile pfn_WinCreateStrRef_t g_native_WinCreateStrRef = NULL;
static volatile pfn_WinDeleteStr_t    g_native_WinDeleteStr    = NULL;
static volatile pfn_WinDupStr_t       g_native_WinDupStr       = NULL;
static volatile pfn_WinGetRawBuf_t    g_native_WinGetRawBuf    = NULL;
static volatile pfn_WinCmpStrOrd_t    g_native_WinCmpStrOrd    = NULL;

static void ensure_hstr_probed(void) {
    if (__atomic_load_n(&g_hstr_probed, __ATOMIC_ACQUIRE) != 0) {
        return;
    }
    HANDLE_W hCB = CALL_IMP(GetModuleHandleW, g_w_combase);
    if (!hCB) {
        hCB = CALL_IMP(LoadLibraryW, g_w_combase);
    }
    if (hCB) {
        pfn_WinCreateStr_t    c1 = (pfn_WinCreateStr_t)CALL_IMP(GetProcAddress, hCB, "WindowsCreateString");
        pfn_WinCreateStrRef_t c2 = (pfn_WinCreateStrRef_t)CALL_IMP(GetProcAddress, hCB, "WindowsCreateStringReference");
        pfn_WinDeleteStr_t    c3 = (pfn_WinDeleteStr_t)CALL_IMP(GetProcAddress, hCB, "WindowsDeleteString");
        pfn_WinDupStr_t       c4 = (pfn_WinDupStr_t)CALL_IMP(GetProcAddress, hCB, "WindowsDuplicateString");
        pfn_WinGetRawBuf_t    c5 = (pfn_WinGetRawBuf_t)CALL_IMP(GetProcAddress, hCB, "WindowsGetStringRawBuffer");
        pfn_WinCmpStrOrd_t    c6 = (pfn_WinCmpStrOrd_t)CALL_IMP(GetProcAddress, hCB, "WindowsCompareStringOrdinal");
        if (c1 && c2 && c3 && c4 && c5 && c6) {
            g_native_WinCreateStr    = c1;
            g_native_WinCreateStrRef = c2;
            g_native_WinDeleteStr    = c3;
            g_native_WinDupStr       = c4;
            g_native_WinGetRawBuf    = c5;
            g_native_WinCmpStrOrd    = c6;
        }
    }
    __atomic_store_n(&g_hstr_probed, 1, __ATOMIC_RELEASE);
}

static const WCHAR_W g_empty_wstr[1] = { 0 };

HRESULT_W W7_API WindowsCreateString(const WCHAR_W *sourceString, UINT_W length, HSTRING_W *string) {
    ensure_hstr_probed();
    if (g_native_WinCreateStr) {
        return g_native_WinCreateStr(sourceString, length, string);
    }
    if (!string) return E_INVALIDARG_W;
    *string = NULL;
    if (length == 0) return S_OK_W;
    if (!sourceString) return E_POINTER_W;

    SIZE_T_W bytes = sizeof(HSTRING_ALLOC_W) + (SIZE_T_W)length * sizeof(WCHAR_W);
    if (bytes < (SIZE_T_W)length) return E_OUTOFMEMORY_W;

    HANDLE_W heap = CALL_IMP0(GetProcessHeap);
    HSTRING_ALLOC_W *alloc = (HSTRING_ALLOC_W *)CALL_IMP(HeapAlloc, heap, 0, bytes);
    if (!alloc) return E_OUTOFMEMORY_W;

    alloc->Header.Flags     = 0;
    alloc->Header.Length    = length;
    alloc->Header.Padding1  = 0;
    alloc->Header.Padding2  = 0;
    alloc->Header.StringRef = alloc->Data;
    alloc->RefCount         = 1;

    for (UINT_W i = 0; i < length; ++i) {
        alloc->Data[i] = sourceString[i];
    }
    alloc->Data[length] = 0;

    *string = &alloc->Header;
    return S_OK_W;
}

HRESULT_W W7_API WindowsCreateStringReference(
    const WCHAR_W    *sourceString,
    UINT_W            length,
    HSTRING_HEADER_W *hstringHeader,
    HSTRING_W        *string)
{
    ensure_hstr_probed();
    if (g_native_WinCreateStrRef) {
        return g_native_WinCreateStrRef(sourceString, length, hstringHeader, string);
    }
    if (!string || !hstringHeader) return E_INVALIDARG_W;
    *string = NULL;
    if (length != 0 && !sourceString) return E_POINTER_W;
    if (sourceString && sourceString[length] != 0) return E_STRING_NOT_NULL_TERMINATED_W;

    if (length != 0) {
        hstringHeader->Flags     = WRHF_STRING_REFERENCE;
        hstringHeader->Length    = length;
        hstringHeader->Padding1  = 0;
        hstringHeader->Padding2  = 0;
        hstringHeader->StringRef = sourceString;
        *string = hstringHeader;
    }
    return S_OK_W;
}

HRESULT_W W7_API WindowsDeleteString(HSTRING_W string) {
    ensure_hstr_probed();
    if (g_native_WinDeleteStr) {
        return g_native_WinDeleteStr(string);
    }
    if (string && !(string->Flags & WRHF_STRING_REFERENCE)) {
        HSTRING_ALLOC_W *alloc = (HSTRING_ALLOC_W *)string;
        if (__atomic_sub_fetch(&alloc->RefCount, 1, __ATOMIC_SEQ_CST) == 0) {
            HANDLE_W heap = CALL_IMP0(GetProcessHeap);
            CALL_IMP(HeapFree, heap, 0, alloc);
        }
    }
    return S_OK_W;
}

HRESULT_W W7_API WindowsDuplicateString(HSTRING_W string, HSTRING_W *newString) {
    ensure_hstr_probed();
    if (g_native_WinDupStr) {
        return g_native_WinDupStr(string, newString);
    }
    if (!newString) return E_INVALIDARG_W;
    *newString = NULL;
    if (!string) return S_OK_W;

    if (string->Flags & WRHF_STRING_REFERENCE) {
        return WindowsCreateString(string->StringRef, string->Length, newString);
    }
    HSTRING_ALLOC_W *alloc = (HSTRING_ALLOC_W *)string;
    __atomic_add_fetch(&alloc->RefCount, 1, __ATOMIC_SEQ_CST);
    *newString = string;
    return S_OK_W;
}

W7_API const WCHAR_W * WindowsGetStringRawBuffer(HSTRING_W string, UINT_W *length) {
    ensure_hstr_probed();
    if (g_native_WinGetRawBuf) {
        return g_native_WinGetRawBuf(string, length);
    }
    if (!string) {
        if (length) *length = 0;
        return g_empty_wstr;
    }
    if (length) *length = string->Length;
    return string->StringRef ? string->StringRef : g_empty_wstr;
}

HRESULT_W W7_API WindowsCompareStringOrdinal(HSTRING_W string1, HSTRING_W string2, int32_t *result) {
    ensure_hstr_probed();
    if (g_native_WinCmpStrOrd) {
        return g_native_WinCmpStrOrd(string1, string2, result);
    }
    if (!result) return E_INVALIDARG_W;
    UINT_W len1 = 0, len2 = 0;
    const WCHAR_W *buf1 = WindowsGetStringRawBuffer(string1, &len1);
    const WCHAR_W *buf2 = WindowsGetStringRawBuffer(string2, &len2);
    int32_t cmp = CALL_IMP(CompareStringOrdinal, buf1, (int32_t)len1, buf2, (int32_t)len2, FALSE_W);
    if (cmp == 0) return E_INVALIDARG_W;
    *result = cmp - 2;
    return S_OK_W;
}

/* =========================================================================
 * 4. Kernel32 / User32 / DXGI / D3D11 / Winsock2
 * ========================================================================= */

HRESULT_W W7_API SetThreadDescription(HANDLE_W hThread, const WCHAR_W *lpThreadDescription) {
    ensure_core_os_probed();
    if (g_native_SetThreadDesc) {
        return g_native_SetThreadDesc(hThread, lpThreadDescription);
    }
    return S_OK_W;
}

void W7_API GetSystemTimePreciseAsFileTime(FILETIME_W *lpSystemTimeAsFileTime) {
    ensure_core_os_probed();
    if (g_native_PreciseTime) {
        g_native_PreciseTime(lpSystemTimeAsFileTime);
        return;
    }
    if (lpSystemTimeAsFileTime) {
        CALL_IMP(GetSystemTimeAsFileTime, lpSystemTimeAsFileTime);
    }
}

/*
 * AdjustWindowRectExForDpi:
 *   - Windows 10 / 11 x64: Calls real USER32.dll!AdjustWindowRectExForDpi for
 *     exact Per-Monitor V2 DPI frame borders & 1:1 mouse coordinate alignment.
 *   - Windows 7 SP1 x64: UnityPlayer.dll passes dpi=96 when GetDpiForWindow is
 *     unavailable, while Spaceflight Simulator.exe's <dpiAware>True/PM</dpiAware>
 *     manifest already configures system non-client metrics in physical pixels.
 *     Calling USER32!AdjustWindowRectEx directly guarantees GetClientRect matches
 *     the D3D11 SwapChain backbuffer 1:1 even at 125% / 150% DPI on Windows 7.
 */
BOOL_W W7_API AdjustWindowRectExForDpi(
    RECT_W *lpRect,
    DWORD_W dwStyle,
    BOOL_W  bMenu,
    DWORD_W dwExStyle,
    UINT_W  dpi)
{
    if (!lpRect) {
        CALL_IMP(SetLastError, ERROR_INVALID_PARAMETER_W);
        return FALSE_W;
    }
    ensure_core_os_probed();
    if (g_native_AdjustRectDpi) {
        return g_native_AdjustRectDpi(lpRect, dwStyle, bMenu, dwExStyle, dpi);
    }
    (void)dpi;
    return CALL_IMP(AdjustWindowRectEx, lpRect, dwStyle, bMenu, dwExStyle);
}

static volatile int32_t                g_dxgi_probed = 0;
static volatile pfn_CreateDXGIFactory2_t g_pfnCreateDXGIFactory2 = NULL;
static volatile pfn_CreateDXGIFactory1_t g_pfnCreateDXGIFactory1 = NULL;
static volatile pfn_CreateDXGIFactory1_t g_pfnCreateDXGIFactory0 = NULL;

/*
 * CreateDXGIFactory2:
 *   - Windows 10 / 11 (and Win7 Platform Update): Calls real dxgi.dll!CreateDXGIFactory2
 *     so modern GPUs get full DXGI 1.3-1.6 Flip-Model / Variable Refresh Rate (144Hz+)
 *     and IDXGIFactory6 high-performance discrete GPU selection.
 *   - Stock Windows 7 SP1 (with or without KB2670838) & WARP: Falls back cleanly to
 *     CreateDXGIFactory1 -> CreateDXGIFactory.
 */
HRESULT_W W7_API CreateDXGIFactory2(UINT_W Flags, const GUID_W *riid, void **ppFactory) {
    if (!riid || !ppFactory) return E_INVALIDARG_W;
    *ppFactory = NULL;

    if (__atomic_load_n(&g_dxgi_probed, __ATOMIC_ACQUIRE) == 0) {
        HANDLE_W hDxgi = CALL_IMP(LoadLibraryW, g_w_dxgi);
        if (!hDxgi) return E_FAIL_W;
        g_pfnCreateDXGIFactory2 = (pfn_CreateDXGIFactory2_t)CALL_IMP(GetProcAddress, hDxgi, "CreateDXGIFactory2");
        g_pfnCreateDXGIFactory1 = (pfn_CreateDXGIFactory1_t)CALL_IMP(GetProcAddress, hDxgi, "CreateDXGIFactory1");
        g_pfnCreateDXGIFactory0 = (pfn_CreateDXGIFactory1_t)CALL_IMP(GetProcAddress, hDxgi, "CreateDXGIFactory");
        __atomic_store_n(&g_dxgi_probed, 1, __ATOMIC_RELEASE);
    }

    if (g_pfnCreateDXGIFactory2) {
        HRESULT_W hr2 = g_pfnCreateDXGIFactory2(Flags, riid, ppFactory);
        if (hr2 >= 0) return hr2;
    }
    if (g_pfnCreateDXGIFactory1) {
        HRESULT_W hr1 = g_pfnCreateDXGIFactory1(riid, ppFactory);
        if (hr1 >= 0 || !g_pfnCreateDXGIFactory0) return hr1;
    }
    if (g_pfnCreateDXGIFactory0) {
        return g_pfnCreateDXGIFactory0(riid, ppFactory);
    }
    return E_NOINTERFACE_W;
}

static volatile int32_t        g_d3d11_probed = 0;
static volatile pfn_D3D11On12_t g_native_D3D11On12 = NULL;

HRESULT_W W7_API D3D11On12CreateDevice(
    void          *pDevice,
    UINT_W         Flags,
    const void    *pFeatureLevels,
    UINT_W         FeatureLevels,
    void * const  *ppCommandQueues,
    UINT_W         NumQueues,
    UINT_W         NodeMask,
    void         **ppDevice,
    void         **ppImmediateContext,
    void          *pChosenFeatureLevel)
{
    if (__atomic_load_n(&g_d3d11_probed, __ATOMIC_ACQUIRE) == 0) {
        HANDLE_W hD3D11 = CALL_IMP(GetModuleHandleW, g_w_d3d11);
        if (!hD3D11) {
            hD3D11 = CALL_IMP(LoadLibraryW, g_w_d3d11);
        }
        if (hD3D11) {
            g_native_D3D11On12 = (pfn_D3D11On12_t)CALL_IMP(GetProcAddress, hD3D11, "D3D11On12CreateDevice");
        }
        __atomic_store_n(&g_d3d11_probed, 1, __ATOMIC_RELEASE);
    }
    if (g_native_D3D11On12) {
        return g_native_D3D11On12(
            pDevice, Flags, pFeatureLevels, FeatureLevels,
            ppCommandQueues, NumQueues, NodeMask,
            ppDevice, ppImmediateContext, pChosenFeatureLevel
        );
    }
    if (ppDevice) *ppDevice = NULL;
    if (ppImmediateContext) *ppImmediateContext = NULL;
    return E_NOTIMPL_W;
}

int32_t W7_API GetAddrInfoExCancel(HANDLE_W *lpHandle) {
    (void)lpHandle;
    return WSAEINVAL_W;
}

BOOL_W W7_API DllMain(HANDLE_W hinstDLL, DWORD_W fdwReason, PVOID_W lpvReserved) {
    (void)lpvReserved;
    if (fdwReason == 1) {
        CALL_IMP(DisableThreadLibraryCalls, hinstDLL);
    }
    return TRUE_W;
}
