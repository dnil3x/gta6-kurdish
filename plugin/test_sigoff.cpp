// usage: test_sigoff <plugin> <image> <mode>   mode: before | after | manual | restore | none
#include <windows.h>
#include <cstdio>
#include <cstring>
int wmain(int c, wchar_t** v) {
    const DWORD rva = 0x8EC205; const wchar_t* m = v[3];
    auto map = [&]() -> BYTE* {
        if (wcscmp(m, L"manual")) return (BYTE*)LoadLibraryExW(v[2], nullptr, DONT_RESOLVE_DLL_REFERENCES);
        // private copy of the image, as a launcher that maps it itself would make
        HMODULE h = LoadLibraryExW(v[2], nullptr, LOAD_LIBRARY_AS_IMAGE_RESOURCE); BYTE* s = (BYTE*)((ULONG_PTR)h & ~(ULONG_PTR)3);
        SIZE_T n = 0x900000; BYTE* p = (BYTE*)VirtualAlloc(nullptr, n, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE); memcpy(p, s, n); FreeLibrary(h);
        DWORD o; VirtualProtect(p, n, PAGE_EXECUTE_READ, &o); return p; };
    BYTE* b = nullptr; LARGE_INTEGER f, t0, t1; QueryPerformanceFrequency(&f);
    if (!wcscmp(m, L"after")) { b = map(); printf("before plugin: %02X %02X %02X\n", b[rva], b[rva + 1], b[rva + 2]); }
    if (wcscmp(m, L"none") && !LoadLibraryW(v[1])) { printf("plugin load failed %lu\n", GetLastError()); return 2; }
    if (!b) { Sleep(150); b = map(); }
    if (!b) { printf("image load failed %lu\n", GetLastError()); return 2; }
    QueryPerformanceCounter(&t0); int at = -1; BYTE want[3] = {0x30, 0xD2, 0x90};
    auto off = [&] { return memcmp(b + rva, want, 3) == 0; };
    bool now = off(); while (!off()) { QueryPerformanceCounter(&t1); if (t1.QuadPart - t0.QuadPart > f.QuadPart * 5) break; }
    QueryPerformanceCounter(&t1);
    printf("%ls: off immediately=%d, off=%d after %.2f ms\n", m, now, off(), (t1.QuadPart - t0.QuadPart) * 1000.0 / f.QuadPart);
    if (!wcscmp(m, L"restore")) { Sleep(100); DWORD o; VirtualProtect(b + rva, 3, PAGE_EXECUTE_READWRITE, &o); BYTE s[3] = {0x0F, 0x94, 0xC2}; memcpy(b + rva, s, 3); Sleep(200); printf("restored by launcher, off again=%d\n", off()); }
    return off() ? 0 : 1;
}
