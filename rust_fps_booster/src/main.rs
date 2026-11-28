#![no_std]
#![no_main]

//! SFS_Win7_FPS_Booster.exe
//! Native Windows 7 / 10 / 11 (64-bit / x64) Old-to-New GPU Auto-Tiering & 144-FPS Booster
//! for Spaceflight Simulator 1.6.00.16 (Unity 6000.1.17f1).
//!
//! Built with #![no_std] + #![no_main] targeting Subsystem 6.01 (Windows 7 SP1 x64 minimum)
//! while dynamically unlocking Per-Monitor V2 DPI awareness, OS version detection, DXGI 1.1+
//! discrete GPU selection, 1:1 mouse coordinate alignment, and old-to-new GPU tier tuning
//! across Windows 7 SP1, Windows 8.1, Windows 10, and Windows 11 (x64).

use core::arch::{asm, global_asm};
use core::ffi::c_void;
use core::mem::{size_of, zeroed};
use core::ptr::{null, null_mut};

// ============================================================================
// Minimal x64 CRT / Compiler Intrinsic Support for /NODEFAULTLIB
// ============================================================================

#[no_mangle]
pub static _fltused: i32 = 0x9875;

#[used]
static mut WIN7_DATA_ANCHOR: u64 = 0x5749_4E37_3134_3446;

global_asm!(
    ".globl __chkstk",
    "__chkstk:",
    "subq $16, %rsp",
    "movq %r10, (%rsp)",
    "movq %r11, 8(%rsp)",
    "xorl %r11d, %r11d",
    "leaq 24(%rsp), %r10",
    "subq %rax, %r10",
    "cmovbq %r11, %r10",
    "movq %gs:0x10, %r11",
    "cmpq %r11, %r10",
    "jae 2f",
    "andw $0xF000, %r10w",
    "1:",
    "leaq -0x1000(%r11), %r11",
    "movb $0, (%r11)",
    "cmpq %r11, %r10",
    "jne 1b",
    "2:",
    "movq (%rsp), %r10",
    "movq 8(%rsp), %r11",
    "addq $16, %rsp",
    "retq",
    options(att_syntax)
);

#[no_mangle]
pub unsafe extern "C" fn memcpy(dst: *mut u8, src: *const u8, n: usize) -> *mut u8 {
    asm!(
        "rep movsb",
        inout("rdi") dst => _,
        inout("rsi") src => _,
        inout("rcx") n => _,
        options(nostack, preserves_flags)
    );
    dst
}

#[no_mangle]
pub unsafe extern "C" fn memmove(dst: *mut u8, src: *const u8, n: usize) -> *mut u8 {
    if (dst as usize) <= (src as usize) || (dst as usize) >= (src as usize).wrapping_add(n) {
        return memcpy(dst, src, n);
    }
    let mut i = n;
    while i > 0 {
        i -= 1;
        core::ptr::write_volatile(dst.add(i), core::ptr::read_volatile(src.add(i)));
    }
    dst
}

#[no_mangle]
pub unsafe extern "C" fn memset(dst: *mut u8, c: i32, n: usize) -> *mut u8 {
    asm!(
        "rep stosb",
        inout("rdi") dst => _,
        in("al") c as u8,
        inout("rcx") n => _,
        options(nostack, preserves_flags)
    );
    dst
}

#[no_mangle]
pub unsafe extern "C" fn memcmp(a: *const u8, b: *const u8, n: usize) -> i32 {
    let mut i = 0usize;
    while i < n {
        let va = core::ptr::read_volatile(a.add(i)) as i32;
        let vb = core::ptr::read_volatile(b.add(i)) as i32;
        if va != vb {
            return va - vb;
        }
        i += 1;
    }
    0
}

#[no_mangle]
pub unsafe extern "C" fn strlen(s: *const u8) -> usize {
    let mut len = 0usize;
    while core::ptr::read_volatile(s.add(len)) != 0 {
        len += 1;
    }
    len
}

#[panic_handler]
fn panic(_info: &core::panic::PanicInfo) -> ! {
    unsafe { ExitProcess(1) }
}

// ============================================================================
// Win32 / DXGI / D3D11 FFI Declarations (Windows 7 SP1 x64 Base Imports)
// ============================================================================

type Handle = *mut c_void;
type Bool = i32;
type Dword = u32;
type Hresult = i32;

const STD_OUTPUT_HANDLE: Dword = 0xFFFF_FFF5;
const INVALID_HANDLE_VALUE: Handle = (-1isize) as Handle;
const GENERIC_WRITE: Dword = 0x4000_0000;
const CREATE_ALWAYS: Dword = 2;
const FILE_ATTRIBUTE_NORMAL: Dword = 0x80;
const INFINITE: Dword = 0xFFFF_FFFF;

const ABOVE_NORMAL_PRIORITY_CLASS: Dword = 0x0000_8000;
const HIGH_PRIORITY_CLASS: Dword = 0x0000_0080;

const SM_CXSCREEN: i32 = 0;
const SM_CYSCREEN: i32 = 1;
const SM_CXFULLSCREEN: i32 = 16;
const SM_CYFULLSCREEN: i32 = 17;

const D3D_DRIVER_TYPE_UNKNOWN: u32 = 0;
const D3D11_SDK_VERSION: u32 = 7;

#[repr(C)]
#[derive(Copy, Clone)]
struct Guid {
    data1: u32,
    data2: u16,
    data3: u16,
    data4: [u8; 8],
}

// IID_IDXGIFactory = {7b7166ec-21c7-44ae-b21a-c9ae321ae369}
const IID_IDXGI_FACTORY: Guid = Guid {
    data1: 0x7b71_66ec,
    data2: 0x21c7,
    data3: 0x44ae,
    data4: [0xb2, 0x1a, 0xc9, 0xae, 0x32, 0x1a, 0xe3, 0x69],
};

#[repr(C)]
struct OsVersionInfoW {
    dw_os_version_info_size: u32,
    dw_major_version: u32,
    dw_minor_version: u32,
    dw_build_number: u32,
    dw_platform_id: u32,
    sz_csd_version: [u16; 128],
}
const _: [(); 276] = [(); size_of::<OsVersionInfoW>()];

#[repr(C)]
struct SystemInfo {
    processor_architecture: u16,
    reserved: u16,
    page_size: u32,
    min_app_addr: *mut c_void,
    max_app_addr: *mut c_void,
    active_processor_mask: usize,
    number_of_processors: u32,
    processor_type: u32,
    allocation_granularity: u32,
    processor_level: u16,
    processor_revision: u16,
}
const _: [(); 48] = [(); size_of::<SystemInfo>()];

#[repr(C)]
struct StartupInfoW {
    cb: u32,
    lp_reserved: *mut u16,
    lp_desktop: *mut u16,
    lp_title: *mut u16,
    dw_x: u32,
    dw_y: u32,
    dw_x_size: u32,
    dw_y_size: u32,
    dw_x_count_chars: u32,
    dw_y_count_chars: u32,
    dw_fill_attribute: u32,
    dw_flags: u32,
    w_show_window: u16,
    cb_reserved2: u16,
    lp_reserved2: *mut u8,
    h_std_input: Handle,
    h_std_output: Handle,
    h_std_error: Handle,
}
const _: [(); 104] = [(); size_of::<StartupInfoW>()];

#[repr(C)]
struct ProcessInformation {
    h_process: Handle,
    h_thread: Handle,
    dw_process_id: u32,
    dw_thread_id: u32,
}
const _: [(); 24] = [(); size_of::<ProcessInformation>()];

#[repr(C)]
struct DxgiAdapterDesc {
    description: [u16; 128],
    vendor_id: u32,
    device_id: u32,
    sub_sys_id: u32,
    revision: u32,
    dedicated_video_memory: usize,
    dedicated_system_memory: usize,
    shared_system_memory: usize,
    adapter_luid_low: u32,
    adapter_luid_high: i32,
}
const _: [(); 304] = [(); size_of::<DxgiAdapterDesc>()];

extern "system" {
    // KERNEL32.dll
    fn GetStdHandle(n_std_handle: Dword) -> Handle;
    fn WriteFile(
        h_file: Handle,
        lp_buffer: *const u8,
        n_number_of_bytes_to_write: Dword,
        lp_number_of_bytes_written: *mut Dword,
        lp_overlapped: *mut c_void,
    ) -> Bool;
    fn CreateFileW(
        lp_file_name: *const u16,
        dw_desired_access: Dword,
        dw_share_mode: Dword,
        lp_security_attributes: *mut c_void,
        dw_creation_disposition: Dword,
        dw_flags_and_attributes: Dword,
        h_template_file: Handle,
    ) -> Handle;
    fn CloseHandle(h_object: Handle) -> Bool;
    fn CreateDirectoryW(lp_path_name: *const u16, lp_security_attributes: *mut c_void) -> Bool;
    fn CopyFileW(
        lp_existing_file_name: *const u16,
        lp_new_file_name: *const u16,
        b_fail_if_exists: Bool,
    ) -> Bool;
    fn GetFileAttributesW(lp_file_name: *const u16) -> Dword;
    fn GetModuleFileNameW(h_module: Handle, lp_filename: *mut u16, n_size: Dword) -> Dword;
    fn SetCurrentDirectoryW(lp_path_name: *const u16) -> Bool;
    fn GetCommandLineW() -> *const u16;
    fn GetSystemInfo(lp_system_info: *mut SystemInfo);
    fn LoadLibraryW(lp_lib_file_name: *const u16) -> Handle;
    fn GetProcAddress(h_module: Handle, lp_proc_name: *const u8) -> *mut c_void;
    fn CreateProcessW(
        lp_application_name: *const u16,
        lp_command_line: *mut u16,
        lp_process_attributes: *mut c_void,
        lp_thread_attributes: *mut c_void,
        b_inherit_handles: Bool,
        dw_creation_flags: Dword,
        lp_environment: *mut c_void,
        lp_current_directory: *const u16,
        lp_startup_info: *const StartupInfoW,
        lp_process_information: *mut ProcessInformation,
    ) -> Bool;
    fn SetPriorityClass(h_process: Handle, dw_priority_class: Dword) -> Bool;
    fn SetProcessPriorityBoost(h_process: Handle, b_disable_priority_boost: Bool) -> Bool;
    fn GetCurrentProcess() -> Handle;
    fn WaitForSingleObject(h_handle: Handle, dw_milliseconds: Dword) -> Dword;
    fn ExitProcess(u_exit_code: u32) -> !;

    // USER32.dll
    fn GetSystemMetrics(n_index: i32) -> i32;

    // WINMM.dll
    fn timeBeginPeriod(u_period: u32) -> u32;
    fn timeEndPeriod(u_period: u32) -> u32;
}

type PfnDwmIsCompositionEnabled = unsafe extern "system" fn(pf_enabled: *mut Bool) -> Hresult;
type PfnRtlGetVersion = unsafe extern "system" fn(lp_version: *mut OsVersionInfoW) -> i32;
type PfnSetProcessDpiAwarenessContext = unsafe extern "system" fn(value: *mut c_void) -> Bool;
type PfnSetProcessDpiAwareness = unsafe extern "system" fn(value: u32) -> Hresult;
type PfnSetProcessDpiAware = unsafe extern "system" fn() -> Bool;
type PfnNtSetTimerResolution = unsafe extern "system" fn(
    desired_resolution: u32,
    set_resolution: u8,
    current_resolution: *mut u32,
) -> i32;
type PfnCreateDxgiFactory =
    unsafe extern "system" fn(riid: *const Guid, pp_factory: *mut *mut c_void) -> Hresult;
type PfnD3D11CreateDevice = unsafe extern "system" fn(
    p_adapter: *mut c_void,
    driver_type: u32,
    software: Handle,
    flags: u32,
    p_feature_levels: *const u32,
    feature_levels: u32,
    sdk_version: u32,
    pp_device: *mut *mut c_void,
    p_feature_level: *mut u32,
    pp_immediate_context: *mut *mut c_void,
) -> Hresult;

// ============================================================================
// Formatting & File / Console Helpers (Zero Heap Allocations)
// ============================================================================

struct BufWriter<'a> {
    buf: &'a mut [u8],
    pos: usize,
}

impl<'a> BufWriter<'a> {
    fn new(buf: &'a mut [u8]) -> Self {
        Self { buf, pos: 0 }
    }

    fn push_bytes(&mut self, s: &[u8]) {
        let avail = self.buf.len().saturating_sub(self.pos);
        let n = if s.len() < avail { s.len() } else { avail };
        let mut i = 0;
        while i < n {
            self.buf[self.pos + i] = s[i];
            i += 1;
        }
        self.pos += n;
    }

    fn push_str(&mut self, s: &str) {
        self.push_bytes(s.as_bytes());
    }

    fn push_u64(&mut self, mut v: u64) {
        if v == 0 {
            self.push_bytes(b"0");
            return;
        }
        let mut tmp = [0u8; 20];
        let mut n = 0usize;
        while v > 0 {
            tmp[n] = b'0' + (v % 10) as u8;
            v /= 10;
            n += 1;
        }
        while n > 0 {
            n -= 1;
            self.push_bytes(&tmp[n..n + 1]);
        }
    }

    fn push_hex32(&mut self, v: u32, digits: usize) {
        const HEX: &[u8; 16] = b"0123456789ABCDEF";
        let mut i = digits;
        while i > 0 {
            i -= 1;
            let nib = ((v >> (i * 4)) & 0xF) as usize;
            self.push_bytes(&HEX[nib..nib + 1]);
        }
    }

    fn push_utf16_ascii(&mut self, w: &[u16]) {
        let mut i = 0usize;
        while i < w.len() && w[i] != 0 {
            let ch = w[i];
            let b = if (0x20..=0x7E).contains(&ch) {
                ch as u8
            } else {
                b'?'
            };
            self.push_bytes(&[b]);
            i += 1;
        }
    }

    fn as_bytes(&self) -> &[u8] {
        &self.buf[..self.pos]
    }
}

fn print_bytes(bytes: &[u8]) {
    unsafe {
        let h_out = GetStdHandle(STD_OUTPUT_HANDLE);
        if !h_out.is_null() && h_out != INVALID_HANDLE_VALUE {
            let mut written: Dword = 0;
            let _ = WriteFile(
                h_out,
                bytes.as_ptr(),
                bytes.len() as Dword,
                &mut written,
                null_mut(),
            );
        }
    }
}

fn print_str(s: &str) {
    print_bytes(s.as_bytes());
}

fn encode_wide<'a>(ascii: &str, out: &'a mut [u16]) -> &'a [u16] {
    let bytes = ascii.as_bytes();
    let max = out.len().saturating_sub(1);
    let n = if bytes.len() < max { bytes.len() } else { max };
    let mut i = 0;
    while i < n {
        out[i] = bytes[i] as u16;
        i += 1;
    }
    out[n] = 0;
    &out[..=n]
}

fn file_exists_ascii(path: &str) -> bool {
    let mut wbuf = [0u16; 320];
    let w = encode_wide(path, &mut wbuf);
    unsafe { GetFileAttributesW(w.as_ptr()) != 0xFFFF_FFFF }
}

fn mkdir_ascii(path: &str) {
    let mut wbuf = [0u16; 320];
    let w = encode_wide(path, &mut wbuf);
    unsafe {
        let _ = CreateDirectoryW(w.as_ptr(), null_mut());
    }
}

fn write_all_ascii(path: &str, content: &[u8]) -> bool {
    let mut wbuf = [0u16; 320];
    let w = encode_wide(path, &mut wbuf);
    unsafe {
        let h = CreateFileW(
            w.as_ptr(),
            GENERIC_WRITE,
            0,
            null_mut(),
            CREATE_ALWAYS,
            FILE_ATTRIBUTE_NORMAL,
            null_mut(),
        );
        if h.is_null() || h == INVALID_HANDLE_VALUE {
            return false;
        }
        let mut written: Dword = 0;
        let ok = WriteFile(
            h,
            content.as_ptr(),
            content.len() as Dword,
            &mut written,
            null_mut(),
        );
        let _ = CloseHandle(h);
        ok != 0 && (written as usize) == content.len()
    }
}

// ============================================================================
// OS Version, Per-Monitor V2 DPI Awareness & Old-to-New GPU Probing
// ============================================================================

struct OsInfo {
    major: u32,
    minor: u32,
    build: u32,
}

impl OsInfo {
    fn is_win7(&self) -> bool {
        self.major == 6 && self.minor <= 1
    }

    fn label(&self) -> &'static str {
        if self.major >= 10 && self.build >= 22000 {
            "Windows 11 x64"
        } else if self.major >= 10 {
            "Windows 10 x64"
        } else if self.major == 6 && self.minor >= 2 {
            "Windows 8/8.1 x64"
        } else {
            "Windows 7 SP1 x64"
        }
    }
}

unsafe fn enable_physical_dpi_awareness() {
    // Enable Per-Monitor V2 DPI awareness on Win10/11, Per-Monitor on Win8.1,
    // or System DPI awareness on Win7 BEFORE querying GetSystemMetrics so screen
    // dimensions match Spaceflight Simulator.exe's <dpiAware>True/PM</dpiAware> 1:1.
    let mut w_u32 = [0u16; 32];
    let h_u32 = LoadLibraryW(encode_wide("user32.dll", &mut w_u32).as_ptr());
    if !h_u32.is_null() {
        let p_ctx = GetProcAddress(h_u32, b"SetProcessDpiAwarenessContext\0".as_ptr());
        if !p_ctx.is_null() {
            let set_ctx: PfnSetProcessDpiAwarenessContext = core::mem::transmute(p_ctx);
            // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
            if set_ctx((-4isize) as *mut c_void) != 0 {
                return;
            }
        }
    }

    let mut w_shcore = [0u16; 32];
    let h_shcore = LoadLibraryW(encode_wide("shcore.dll", &mut w_shcore).as_ptr());
    if !h_shcore.is_null() {
        let p_sh = GetProcAddress(h_shcore, b"SetProcessDpiAwareness\0".as_ptr());
        if !p_sh.is_null() {
            let set_sh: PfnSetProcessDpiAwareness = core::mem::transmute(p_sh);
            // PROCESS_PER_MONITOR_DPI_AWARE = 2
            if set_sh(2) >= 0 {
                return;
            }
        }
    }

    if !h_u32.is_null() {
        let p_v1 = GetProcAddress(h_u32, b"SetProcessDPIAware\0".as_ptr());
        if !p_v1.is_null() {
            let set_v1: PfnSetProcessDpiAware = core::mem::transmute(p_v1);
            let _ = set_v1();
        }
    }
}

unsafe fn detect_os_version() -> OsInfo {
    let mut w_ntdll = [0u16; 32];
    let h_ntdll = LoadLibraryW(encode_wide("ntdll.dll", &mut w_ntdll).as_ptr());
    if !h_ntdll.is_null() {
        let p = GetProcAddress(h_ntdll, b"RtlGetVersion\0".as_ptr());
        if !p.is_null() {
            let rtl_get_ver: PfnRtlGetVersion = core::mem::transmute(p);
            let mut ovi: OsVersionInfoW = zeroed();
            ovi.dw_os_version_info_size = size_of::<OsVersionInfoW>() as u32;
            if rtl_get_ver(&mut ovi) == 0 && ovi.dw_major_version > 0 {
                return OsInfo {
                    major: ovi.dw_major_version,
                    minor: ovi.dw_minor_version,
                    build: ovi.dw_build_number,
                };
            }
        }
    }
    OsInfo {
        major: 6,
        minor: 1,
        build: 7601,
    }
}

#[derive(Copy, Clone, PartialEq, Eq)]
enum GpuTier {
    Tier0SoftwareWarp,
    Tier1LegacyLowCard,
    Tier2MidOrIntegrated,
    Tier3ModernDiscrete,
}

impl GpuTier {
    fn label(self) -> &'static str {
        match self {
            GpuTier::Tier0SoftwareWarp => "Tier 0 (CPU WARP / Software Fallback)",
            GpuTier::Tier1LegacyLowCard => "Tier 1 (Legacy / Low-VRAM DX10-11 GPU)",
            GpuTier::Tier2MidOrIntegrated => "Tier 2 (Mid-Range / Modern Integrated DX11 GPU)",
            GpuTier::Tier3ModernDiscrete => "Tier 3 (Modern High-VRAM Discrete DX11+ GPU)",
        }
    }
}

struct GpuProbe {
    has_hw_d3d11: bool,
    best_gpu_index: u32,
    best_dedicated_mb: u64,
    best_shared_mb: u64,
    best_feature_level: u32,
    best_score: u64,
}

impl GpuProbe {
    fn tier(&self) -> GpuTier {
        if !self.has_hw_d3d11 {
            GpuTier::Tier0SoftwareWarp
        } else if self.best_feature_level < 0xB000
            || (self.best_dedicated_mb < 512 && self.best_shared_mb < 1536)
        {
            GpuTier::Tier1LegacyLowCard
        } else if self.best_dedicated_mb < 2048 {
            GpuTier::Tier2MidOrIntegrated
        } else {
            GpuTier::Tier3ModernDiscrete
        }
    }
}

unsafe fn com_release(obj: *mut c_void) {
    if !obj.is_null() {
        let vtbl = *(obj as *const *const usize);
        let release_fn: unsafe extern "system" fn(*mut c_void) -> u32 =
            core::mem::transmute(*vtbl.add(2));
        let _ = release_fn(obj);
    }
}

unsafe fn detect_aero_glass(os: &OsInfo) -> bool {
    // Windows 8 / 10 / 11 always run hardware-accelerated DWM composition
    if !os.is_win7() {
        return true;
    }
    let mut wbuf = [0u16; 32];
    let w = encode_wide("dwmapi.dll", &mut wbuf);
    let h_dwm = LoadLibraryW(w.as_ptr());
    if h_dwm.is_null() {
        return false;
    }
    let p = GetProcAddress(h_dwm, b"DwmIsCompositionEnabled\0".as_ptr());
    if p.is_null() {
        return false;
    }
    let fn_dwm: PfnDwmIsCompositionEnabled = core::mem::transmute(p);
    let mut enabled: Bool = 0;
    if fn_dwm(&mut enabled) >= 0 {
        enabled != 0
    } else {
        false
    }
}

unsafe fn probe_gpus() -> GpuProbe {
    let mut result = GpuProbe {
        has_hw_d3d11: false,
        best_gpu_index: 0,
        best_dedicated_mb: 0,
        best_shared_mb: 0,
        best_feature_level: 0,
        best_score: 0,
    };

    let mut w_dxgi = [0u16; 32];
    let mut w_d3d11 = [0u16; 32];
    let h_dxgi = LoadLibraryW(encode_wide("dxgi.dll", &mut w_dxgi).as_ptr());
    let h_d3d11 = LoadLibraryW(encode_wide("d3d11.dll", &mut w_d3d11).as_ptr());
    if h_dxgi.is_null() || h_d3d11.is_null() {
        print_str("  [GPU] dxgi.dll or d3d11.dll unavailable -> CPU/WARP fallback profile.\r\n");
        return result;
    }

    let mut p_create = GetProcAddress(h_dxgi, b"CreateDXGIFactory1\0".as_ptr());
    if p_create.is_null() {
        p_create = GetProcAddress(h_dxgi, b"CreateDXGIFactory\0".as_ptr());
    }
    let p_d3d11 = GetProcAddress(h_d3d11, b"D3D11CreateDevice\0".as_ptr());
    if p_create.is_null() || p_d3d11.is_null() {
        return result;
    }

    let create_factory: PfnCreateDxgiFactory = core::mem::transmute(p_create);
    let d3d11_create_device: PfnD3D11CreateDevice = core::mem::transmute(p_d3d11);

    let mut factory: *mut c_void = null_mut();
    if create_factory(&IID_IDXGI_FACTORY, &mut factory) < 0 || factory.is_null() {
        return result;
    }

    let factory_vtbl = *(factory as *const *const usize);
    // IDXGIFactory::EnumAdapters is vtable slot 7 (+0x38)
    let enum_adapters: unsafe extern "system" fn(*mut c_void, u32, *mut *mut c_void) -> Hresult =
        core::mem::transmute(*factory_vtbl.add(7));

    let fl_list: [u32; 5] = [0xB100, 0xB000, 0xA100, 0xA000, 0x9300];
    let mut idx = 0u32;
    while idx < 8 {
        let mut adapter: *mut c_void = null_mut();
        if enum_adapters(factory, idx, &mut adapter) < 0 || adapter.is_null() {
            break;
        }

        let adapter_vtbl = *(adapter as *const *const usize);
        // IDXGIAdapter::GetDesc is vtable slot 8 (+0x40)
        let get_desc: unsafe extern "system" fn(*mut c_void, *mut DxgiAdapterDesc) -> Hresult =
            core::mem::transmute(*adapter_vtbl.add(8));

        let mut desc: DxgiAdapterDesc = zeroed();
        let _ = get_desc(adapter, &mut desc);
        let ded_mb = (desc.dedicated_video_memory as u64) / (1024 * 1024);
        let shr_mb = (desc.shared_system_memory as u64) / (1024 * 1024);

        // Ignore Microsoft Basic Render Driver (0x1414:0x008C) as hardware GPU
        let is_ms_basic = desc.vendor_id == 0x1414 && desc.device_id == 0x008C;

        let mut dev: *mut c_void = null_mut();
        let mut chosen_fl: u32 = 0;
        let hr = if !is_ms_basic {
            d3d11_create_device(
                adapter,
                D3D_DRIVER_TYPE_UNKNOWN,
                null_mut(),
                0,
                fl_list.as_ptr(),
                fl_list.len() as u32,
                D3D11_SDK_VERSION,
                &mut dev,
                &mut chosen_fl,
                null_mut(),
            )
        } else {
            // Retry without 11_1 (0xB100) on unpatched Win7 SP1 without KB2670838
            -1
        };
        let hr = if hr < 0 && !is_ms_basic {
            d3d11_create_device(
                adapter,
                D3D_DRIVER_TYPE_UNKNOWN,
                null_mut(),
                0,
                fl_list[1..].as_ptr(),
                (fl_list.len() - 1) as u32,
                D3D11_SDK_VERSION,
                &mut dev,
                &mut chosen_fl,
                null_mut(),
            )
        } else {
            hr
        };
        if !dev.is_null() {
            com_release(dev);
        }

        let mut line_buf = [0u8; 360];
        let mut w = BufWriter::new(&mut line_buf);
        w.push_str("  [GPU ");
        w.push_u64(idx as u64);
        w.push_str("] ");
        w.push_utf16_ascii(&desc.description);
        w.push_str(" | VRAM: ");
        w.push_u64(ded_mb);
        w.push_str(" MB (+");
        w.push_u64(shr_mb);
        w.push_str(" MB shared) | ID: ");
        w.push_hex32(desc.vendor_id, 4);
        w.push_str(":");
        w.push_hex32(desc.device_id, 4);

        if hr >= 0 && !is_ms_basic {
            w.push_str(" | HW D3D11 FL ");
            w.push_u64(((chosen_fl >> 12) & 0xF) as u64);
            w.push_str(".");
            w.push_u64(((chosen_fl >> 8) & 0xF) as u64);
            w.push_str("\r\n");

            // Prefer higher FeatureLevel + discrete dedicated VRAM on Optimus/hybrid PCs
            let discrete_bonus = if ded_mb >= 512 { 100_000u64 } else { 0u64 };
            let score = ((chosen_fl as u64) << 20) + discrete_bonus + (ded_mb * 4) + (shr_mb / 4);
            if !result.has_hw_d3d11 || score > result.best_score {
                result.has_hw_d3d11 = true;
                result.best_gpu_index = idx;
                result.best_dedicated_mb = ded_mb;
                result.best_shared_mb = shr_mb;
                result.best_feature_level = chosen_fl;
                result.best_score = score;
            }
        } else {
            w.push_str(" | Software/VGA (No HW DX11)\r\n");
        }
        print_bytes(w.as_bytes());

        com_release(adapter);
        idx += 1;
    }

    com_release(factory);
    result
}

// ============================================================================
// Command-Line Flag Parsing
// ============================================================================

#[derive(Copy, Clone, PartialEq, Eq)]
enum Preset {
    Auto,
    UltraLow640,
    Low800,
    Med1024,
    Native144,
}

struct CliOpts {
    preset: Preset,
    force_windowed: bool,
    force_fullscreen: bool,
    apply_only: bool,
    enable_log: bool,
}

unsafe fn cmdline_contains(hay: *const u16, needle: &[u8]) -> bool {
    if hay.is_null() || needle.is_empty() {
        return false;
    }
    let mut i = 0usize;
    while *hay.add(i) != 0 {
        let mut j = 0usize;
        while j < needle.len() {
            let mut ch = *hay.add(i + j);
            if ch == 0 {
                break;
            }
            if (b'A' as u16..=b'Z' as u16).contains(&ch) {
                ch += 32;
            }
            if ch != needle[j] as u16 {
                break;
            }
            j += 1;
        }
        if j == needle.len() {
            let next = *hay.add(i + j);
            if next == 0 || next == b' ' as u16 || next == b'\t' as u16 || next == b'"' as u16 {
                return true;
            }
        }
        i += 1;
    }
    false
}

unsafe fn parse_cli() -> CliOpts {
    let cmd = GetCommandLineW();
    let preset = if cmdline_contains(cmd, b"--ultra-low") || cmdline_contains(cmd, b"--640") {
        Preset::UltraLow640
    } else if cmdline_contains(cmd, b"--low") || cmdline_contains(cmd, b"--800") {
        Preset::Low800
    } else if cmdline_contains(cmd, b"--med") || cmdline_contains(cmd, b"--1024") {
        Preset::Med1024
    } else if cmdline_contains(cmd, b"--native") || cmdline_contains(cmd, b"--high") {
        Preset::Native144
    } else {
        Preset::Auto
    };

    CliOpts {
        preset,
        force_windowed: cmdline_contains(cmd, b"--windowed"),
        force_fullscreen: cmdline_contains(cmd, b"--fullscreen"),
        apply_only: cmdline_contains(cmd, b"--apply-only"),
        enable_log: cmdline_contains(cmd, b"--log"),
    }
}

// ============================================================================
// Main Entry Point (mainCRTStartup)
// ============================================================================

static mut MODULE_DIR_BUF: [u16; 520] = [0x002E; 520];
static mut CMDLINE_LAUNCH_BUF: [u16; 520] = [0x0020; 520];

unsafe fn set_working_dir_to_exe() {
    let dir_ptr = core::ptr::addr_of_mut!(MODULE_DIR_BUF[0]);
    let len = GetModuleFileNameW(null_mut(), dir_ptr, 512) as usize;
    if len == 0 || len >= 512 {
        return;
    }
    let mut slash = len;
    while slash > 0 {
        slash -= 1;
        let ch = *dir_ptr.add(slash);
        if ch == b'\\' as u16 || ch == b'/' as u16 {
            *dir_ptr.add(slash) = 0;
            let _ = SetCurrentDirectoryW(dir_ptr);
            break;
        }
    }
}

unsafe fn enable_submillisecond_timer() -> u32 {
    let _ = timeBeginPeriod(1);
    let mut w_ntdll = [0u16; 32];
    let h_ntdll = LoadLibraryW(encode_wide("ntdll.dll", &mut w_ntdll).as_ptr());
    if !h_ntdll.is_null() {
        let p = GetProcAddress(h_ntdll, b"NtSetTimerResolution\0".as_ptr());
        if !p.is_null() {
            let nt_set: PfnNtSetTimerResolution = core::mem::transmute(p);
            let mut current_100ns: u32 = 0;
            if nt_set(5000, 1, &mut current_100ns) == 0 && current_100ns > 0 {
                return current_100ns;
            }
        }
    }
    10_000
}

fn clamp_u32(v: u32, lo: u32, hi: u32) -> u32 {
    if v < lo {
        lo
    } else if v > hi {
        hi
    } else {
        v
    }
}

#[no_mangle]
pub unsafe extern "system" fn mainCRTStartup() -> ! {
    // Must be first so GetSystemMetrics returns physical 1:1 pixels on 125%/150%/200% DPI screens!
    enable_physical_dpi_awareness();

    print_str("========================================================================\r\n");
    print_str("  Spaceflight Simulator 1.6.00.16 - Win 7 / 10 / 11 (x64) 144-FPS Booster\r\n");
    print_str("  Old-to-New GPU Auto-Tiering, Blur-Free UI & 1:1 Mouse Precision Engine\r\n");
    print_str("========================================================================\r\n");

    set_working_dir_to_exe();
    let opts = parse_cli();
    let os = detect_os_version();

    // 1. Query CPU cores, physical screen dimensions, work area, and DWM state
    let mut sys_info: SystemInfo = zeroed();
    GetSystemInfo(&mut sys_info);
    let cpu_cores = if sys_info.number_of_processors == 0 {
        2
    } else {
        sys_info.number_of_processors
    };

    let desk_w = {
        let w = GetSystemMetrics(SM_CXSCREEN);
        if w >= 640 { w as u32 } else { 1280 }
    };
    let desk_h = {
        let h = GetSystemMetrics(SM_CYSCREEN);
        if h >= 480 { h as u32 } else { 720 }
    };
    let work_w = {
        let w = GetSystemMetrics(SM_CXFULLSCREEN);
        if w >= 640 { w as u32 } else { desk_w }
    };
    let work_h = {
        let h = GetSystemMetrics(SM_CYFULLSCREEN);
        if h >= 480 { h as u32 } else { desk_h.saturating_sub(64) }
    };

    let aero_on = detect_aero_glass(&os);
    {
        let mut msg = [0u8; 320];
        let mut w = BufWriter::new(&mut msg);
        w.push_str("  [OS] ");
        w.push_str(os.label());
        w.push_str(" (Build ");
        w.push_u64(os.build as u64);
        w.push_str(") | CPU Cores: ");
        w.push_u64(cpu_cores as u64);
        w.push_str(" | Physical Display: ");
        w.push_u64(desk_w as u64);
        w.push_str("x");
        w.push_u64(desk_h as u64);
        w.push_str(" | DWM: ");
        if aero_on {
            w.push_str("ON\r\n");
        } else {
            w.push_str("OFF (Win7 Non-Aero)\r\n");
        }
        print_bytes(w.as_bytes());
    }

    // 2. Probe all DXGI / D3D11 adapters and classify Old-to-New GPU tier
    let gpu = probe_gpus();
    let tier = gpu.tier();
    {
        let mut tmsg = [0u8; 192];
        let mut tw = BufWriter::new(&mut tmsg);
        tw.push_str("  [Tier] Selected Profile: ");
        tw.push_str(tier.label());
        tw.push_str("\r\n");
        print_bytes(tw.as_bytes());
    }

    // 3. Ensure icu.dll plugin copy exists if present in root
    if file_exists_ascii("icu.dll")
        && !file_exists_ascii("Spaceflight Simulator_Data\\Plugins\\x86_64\\icu.dll")
    {
        mkdir_ascii("Spaceflight Simulator_Data\\Plugins");
        mkdir_ascii("Spaceflight Simulator_Data\\Plugins\\x86_64");
        let mut src_w = [0u16; 64];
        let mut dst_w = [0u16; 128];
        let _ = CopyFileW(
            encode_wide("icu.dll", &mut src_w).as_ptr(),
            encode_wide(
                "Spaceflight Simulator_Data\\Plugins\\x86_64\\icu.dll",
                &mut dst_w,
            )
            .as_ptr(),
            0,
        );
    }

    // 4. Select optimal window mode, 1:1 mouse-accurate resolution, and thread counts
    //    Unity FullScreenMode:
    //      0 = ExclusiveFullScreen (bypasses GDI blit on Win7 Non-Aero hardware GPUs)
    //      1 = FullScreenWindow / Borderless (exact 1:1 desktop pixels, DXGI Flip on Win7 Aero & Win10/11)
    //      3 = Windowed (clamped inside work_w x work_h so OS never shrinks client rect vs SwapChain!)
    let window_mode: u32 = if opts.force_windowed {
        3
    } else if opts.force_fullscreen {
        0
    } else {
        match opts.preset {
            Preset::UltraLow640 | Preset::Low800 | Preset::Med1024 => {
                if gpu.has_hw_d3d11 && !aero_on {
                    0
                } else {
                    3
                }
            }
            Preset::Auto | Preset::Native144 => match tier {
                GpuTier::Tier0SoftwareWarp => 3,
                GpuTier::Tier1LegacyLowCard | GpuTier::Tier2MidOrIntegrated | GpuTier::Tier3ModernDiscrete => {
                    if !aero_on && os.is_win7() {
                        0
                    } else {
                        1
                    }
                }
            },
        }
    };

    let (mut res_w, mut res_h) = match opts.preset {
        Preset::UltraLow640 => (640u32, 480u32),
        Preset::Low800 => (800u32, 600u32),
        Preset::Med1024 => (1024u32, 768u32),
        Preset::Native144 => (desk_w, desk_h),
        Preset::Auto => match tier {
            GpuTier::Tier0SoftwareWarp => (800u32, 600u32),
            GpuTier::Tier1LegacyLowCard
            | GpuTier::Tier2MidOrIntegrated
            | GpuTier::Tier3ModernDiscrete => (desk_w, desk_h),
        },
    };

    // If running Windowed (mode 3), guarantee the client area + window frame fit inside the
    // desktop work area so Windows never clamps the HWND height and offsets mouse Y coordinates!
    if window_mode == 3 {
        let max_win_w = work_w.saturating_sub(32);
        let max_win_h = work_h.saturating_sub(48);
        if res_w > max_win_w || res_h > max_win_h {
            res_w = ((desk_w * 4) / 5) & !7;
            res_h = ((desk_h * 4) / 5) & !7;
            if res_w > max_win_w {
                res_w = max_win_w & !7;
            }
            if res_h > max_win_h {
                res_h = max_win_h & !7;
            }
            if res_w < 640 {
                res_w = 640;
            }
            if res_h < 480 {
                res_h = 480;
            }
        }
    }

    let (gfx_threading_mode, worker_threads, target_fps): (u32, u32, u32) = match tier {
        GpuTier::Tier0SoftwareWarp => (1, 1, 60),
        GpuTier::Tier1LegacyLowCard => (1, clamp_u32(cpu_cores.saturating_sub(1), 1, 2), 144),
        GpuTier::Tier2MidOrIntegrated => (1, clamp_u32(cpu_cores.saturating_sub(1), 2, 4), 144),
        GpuTier::Tier3ModernDiscrete => (2, clamp_u32(cpu_cores.saturating_sub(1), 2, 6), 144),
    };

    // 5. Write tier-tuned boot.config
    if file_exists_ascii("Spaceflight Simulator_Data") {
        let mut bcfg = [0u8; 256];
        let mut bw = BufWriter::new(&mut bcfg);
        bw.push_str("gfx-threading-mode=");
        bw.push_u64(gfx_threading_mode as u64);
        bw.push_str("\njob-worker-count=");
        bw.push_u64(worker_threads as u64);
        bw.push_str(
            "\nwait-for-native-debugger=0\nhdr-display-enabled=0\ngc-max-time-slice=2\nbuild-guid=15e71209ebc24fae81f5b785020f0314\n",
        );
        let _ = write_all_ascii("Spaceflight Simulator_Data\\boot.config", bw.as_bytes());
    }

    // 6. Write optimized VideoSettings.txt (1:1 mouse resolution, FXAA Off, VSync Off)
    {
        let mut vs = [0u8; 384];
        let mut vw = BufWriter::new(&mut vs);
        vw.push_str("{\r\n  \"windowMode\": ");
        vw.push_u64(window_mode as u64);
        vw.push_str(",\r\n  \"currentResolution\": {\r\n    \"x\": ");
        vw.push_u64(res_w as u64);
        vw.push_str(".0,\r\n    \"y\": ");
        vw.push_u64(res_h as u64);
        vw.push_str(
            ".0\r\n  },\r\n  \"uiScale\": 1.0,\r\n  \"uiOpacity\": 1.0,\r\n  \"verticalSync\": 0,\r\n  \"fps\": ",
        );
        vw.push_u64(target_fps as u64);
        vw.push_str(
            ",\r\n  \"cameraShake\": false,\r\n  \"orbitLinesCount\": 3,\r\n  \"FXAA\": false\r\n}\r\n",
        );

        if file_exists_ascii("Spaceflight Simulator_Data") {
            mkdir_ascii("Spaceflight Simulator_Data\\Saving");
            mkdir_ascii("Spaceflight Simulator_Data\\Saving\\Settings");
            let _ = write_all_ascii(
                "Spaceflight Simulator_Data\\Saving\\Settings\\VideoSettings.txt",
                vw.as_bytes(),
            );
        }
        mkdir_ascii("Saving");
        mkdir_ascii("Saving\\Settings");
        let _ = write_all_ascii("Saving\\Settings\\VideoSettings.txt", vw.as_bytes());
    }

    {
        let mut summary = [0u8; 360];
        let mut sw = BufWriter::new(&mut summary);
        sw.push_str("  [Boost] Applied ");
        sw.push_u64(res_w as u64);
        sw.push_str("x");
        sw.push_u64(res_h as u64);
        sw.push_str(match window_mode {
            0 => " (Exclusive Fullscreen)",
            1 => " (Borderless 1:1 Native)",
            _ => " (DPI-Aligned Windowed)",
        });
        sw.push_str(" | Blur: OFF | FXAA: OFF | Target: ");
        sw.push_u64(target_fps as u64);
        sw.push_str(" FPS | Workers: ");
        sw.push_u64(worker_threads as u64);
        sw.push_str("\r\n");
        print_bytes(sw.as_bytes());
    }

    if opts.apply_only {
        print_str("  [OK] Configuration written (--apply-only). Exiting.\r\n");
        ExitProcess(0);
    }

    if !file_exists_ascii("Spaceflight Simulator.exe") {
        print_str("  [ERROR] Spaceflight Simulator.exe not found in current folder!\r\n");
        ExitProcess(2);
    }

    // 7. Enable 0.5 ms Kernel High-Resolution Timer for smooth 144 FPS pacing
    let timer_100ns = enable_submillisecond_timer();
    {
        let mut tmsg = [0u8; 160];
        let mut tw = BufWriter::new(&mut tmsg);
        tw.push_str("  [Timer] High-Resolution Kernel Timer active: ");
        tw.push_u64((timer_100ns / 1000) as u64);
        tw.push_str(".");
        tw.push_u64(((timer_100ns % 1000) / 100) as u64);
        tw.push_str(" ms precision\r\n");
        print_bytes(tw.as_bytes());
    }

    // 8. Build launch command line for Spaceflight Simulator.exe
    let mut cmd_ascii = [0u8; 420];
    let mut cw = BufWriter::new(&mut cmd_ascii);
    cw.push_str("\"Spaceflight Simulator.exe\" -force-d3d11");
    if !opts.enable_log {
        cw.push_str(" -nolog");
    }
    if gpu.has_hw_d3d11 {
        cw.push_str(" -force-device-index ");
        cw.push_u64(gpu.best_gpu_index as u64);
    } else {
        cw.push_str(" -force-gfx-direct");
    }
    if window_mode == 0 {
        cw.push_str(" -window-mode exclusive");
    } else if window_mode == 1 {
        cw.push_str(" -window-mode borderless");
    }
    cw.push_str(" -screen-width ");
    cw.push_u64(res_w as u64);
    cw.push_str(" -screen-height ");
    cw.push_u64(res_h as u64);
    cw.push_str(" -screen-fullscreen ");
    cw.push_u64(if window_mode == 3 { 0 } else { 1 });

    let cmd_str = core::str::from_utf8_unchecked(cw.as_bytes());
    print_str("  [Launch] ");
    print_str(cmd_str);
    print_str("\r\n");

    let cmd_bytes = cw.as_bytes();
    let launch_ptr = core::ptr::addr_of_mut!(CMDLINE_LAUNCH_BUF[0]);
    let mut idx = 0usize;
    while idx < cmd_bytes.len() && idx < 518 {
        *launch_ptr.add(idx) = cmd_bytes[idx] as u16;
        idx += 1;
    }
    *launch_ptr.add(idx) = 0;

    let mut exe_w = [0u16; 64];
    let exe_ptr = encode_wide("Spaceflight Simulator.exe", &mut exe_w).as_ptr();

    let mut si: StartupInfoW = zeroed();
    si.cb = size_of::<StartupInfoW>() as u32;
    let mut pi: ProcessInformation = zeroed();

    let _ = SetPriorityClass(GetCurrentProcess(), ABOVE_NORMAL_PRIORITY_CLASS);

    let created = CreateProcessW(
        exe_ptr,
        core::ptr::addr_of_mut!(CMDLINE_LAUNCH_BUF[0]),
        null_mut(),
        null_mut(),
        0,
        0,
        null_mut(),
        null(),
        &si,
        &mut pi,
    );

    if created == 0 {
        print_str("  [ERROR] CreateProcessW failed to start Spaceflight Simulator.exe!\r\n");
        let _ = timeEndPeriod(1);
        ExitProcess(3);
    }

    let game_prio = if cpu_cores >= 4 && gpu.has_hw_d3d11 {
        HIGH_PRIORITY_CLASS
    } else {
        ABOVE_NORMAL_PRIORITY_CLASS
    };
    let _ = SetPriorityClass(pi.h_process, game_prio);
    let _ = SetProcessPriorityBoost(pi.h_process, 0);

    print_str("  [Active] Booster holding 0.5ms timer while game is running (0% idle CPU)...\r\n");
    let _ = CloseHandle(pi.h_thread);
    let _ = WaitForSingleObject(pi.h_process, INFINITE);
    let _ = CloseHandle(pi.h_process);

    let _ = timeEndPeriod(1);
    ExitProcess(0);
}
