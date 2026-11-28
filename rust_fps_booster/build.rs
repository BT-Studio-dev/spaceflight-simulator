fn main() {
    println!("cargo:rustc-link-arg-bins=/NODEFAULTLIB");
    println!("cargo:rustc-link-arg-bins=/ENTRY:mainCRTStartup");
    println!("cargo:rustc-link-arg-bins=/SUBSYSTEM:CONSOLE,6.01");
    println!("cargo:rustc-link-arg-bins=/OSVERSION:6.1");
    println!("cargo:rustc-link-arg-bins=/DYNAMICBASE");
    println!("cargo:rustc-link-arg-bins=/NXCOMPAT");
    println!("cargo:rustc-link-arg-bins=/STACK:0x100000,0x10000");

    println!("cargo:rustc-link-lib=dylib=kernel32");
    println!("cargo:rustc-link-lib=dylib=user32");
    println!("cargo:rustc-link-lib=dylib=gdi32");
    println!("cargo:rustc-link-lib=dylib=winmm");
}
