// rpf_sigoff: lets GTA VI (Xbox Series builds under VODKA, larp, Ignition) mount archives rebuilt by
// vicerpf, whose signatures no longer match their contents.
//
// Mounting an archive runs `mov al,[rdx+8]; test al,1; sete dl; jmp <open>`: the signature is checked
// unless bit 0 of the mounting device's flags is set. This plugin finds that code in the title image
// and turns `sete dl` into `xor dl,dl` in memory. Nothing on disk changes.
//
// Timing matters: the game mounts its archives a fraction of a second after the launcher maps the image.
//  - The same file is installed twice. 000-rpf-sigoff.dll is loaded by the launcher itself before the
//    image is mapped. 000-rpf-sigoff.asi is loaded by plugin hosts such as ViceHook, which start later.
//  - A loader notification patches the image at the moment it is mapped, with no polling delay.
//  - A guard thread covers images that are mapped by hand, mapped again, or restored by the launcher.
// Nothing here depends on the launcher's version or on the name it gives the image.

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <psapi.h>
#include <cstdarg>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <cwchar>

namespace {

const uint8_t kHead[] = {0x8A, 0x42, 0x08, 0xA8, 0x01};  // mov al,[rdx+8]; test al,1
const uint8_t kSeteDl[] = {0x0F, 0x94, 0xC2};
const uint8_t kXorDl[] = {0x30, 0xD2, 0x90};             // xor dl,dl; nop
const DWORD kCodeSize = 9;                               // head, three bytes, jmp opcode
#ifndef KNOWN_RVA
#define KNOWN_RVA 0x8EC200  // Xbox 1.0.2.1, checked against the code first
#endif
const DWORD kKnownRva = KNOWN_RVA;
const size_t kMinImage = 0x1000000;                      // the title image is ~176 MiB

enum Result { kNotTitle = 0, kPatched = 1, kAlready = 2, kFailed = 3 };

HMODULE g_self = nullptr;
wchar_t g_logPath[MAX_PATH] = {};
wchar_t g_name[MAX_PATH] = {};
volatile LONG g_done = 0;         // the title image was found and its check is off
uint8_t* volatile g_hit = nullptr;  // set by the loader notification, logged by the guard thread

void logf(const wchar_t* fmt, ...) {
    FILE* f = nullptr;
    if (_wfopen_s(&f, g_logPath, L"a, ccs=UTF-8") != 0 || !f) return;
    SYSTEMTIME t;
    GetLocalTime(&t);
    fwprintf(f, L"[%04d-%02d-%02d %02d:%02d:%02d.%03d] %ls: ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond,
             t.wMilliseconds, g_name);
    va_list ap;
    va_start(ap, fmt);
    vfwprintf(f, fmt, ap);
    va_end(ap);
    fputwc(L'\n', f);
    fclose(f);
}

bool isCheck(const uint8_t* p) {
    return memcmp(p, kHead, sizeof kHead) == 0 && p[8] == 0xE9 &&
           (memcmp(p + 5, kSeteDl, 3) == 0 || memcmp(p + 5, kXorDl, 3) == 0);
}

const IMAGE_NT_HEADERS64* headers(const uint8_t* base) {
    auto dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(base);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE || dos->e_lfanew <= 0 || dos->e_lfanew > 0x1000) return nullptr;
    auto nt = reinterpret_cast<const IMAGE_NT_HEADERS64*>(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE || nt->OptionalHeader.Magic != IMAGE_NT_OPTIONAL_HDR64_MAGIC) return nullptr;
    return nt;
}

// The game keeps the name of its own symbol file, whatever the launcher calls the image.
bool namesTitle(const uint8_t* base, size_t size, const IMAGE_NT_HEADERS64* nt) {
    const IMAGE_DATA_DIRECTORY& d = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_DEBUG];
    if (!d.VirtualAddress || d.VirtualAddress + size_t(d.Size) > size) return false;
    auto e = reinterpret_cast<const IMAGE_DEBUG_DIRECTORY*>(base + d.VirtualAddress);
    for (DWORD i = 0; i < d.Size / sizeof *e; i++) {
        if (e[i].Type != IMAGE_DEBUG_TYPE_CODEVIEW || !e[i].AddressOfRawData) continue;
        if (size_t(e[i].AddressOfRawData) + e[i].SizeOfData > size) continue;
        const char* s = reinterpret_cast<const char*>(base + e[i].AddressOfRawData);
        for (DWORD j = 0; j + 8 <= e[i].SizeOfData; j++)
            if (_strnicmp(s + j, "scarlett", 8) == 0) return true;
    }
    return false;
}

// The RVA of the only match in the executable sections, or 0.
DWORD findCode(const uint8_t* base, size_t size, const IMAGE_NT_HEADERS64* nt) {
    auto sec = IMAGE_FIRST_SECTION(nt);
    DWORD found = 0, hits = 0;
    for (WORD i = 0; i < nt->FileHeader.NumberOfSections; i++) {
        if (!(sec[i].Characteristics & IMAGE_SCN_MEM_EXECUTE)) continue;
        size_t at = sec[i].VirtualAddress, end = at + sec[i].Misc.VirtualSize;
        if (end > size) end = size;
        while (at + kCodeSize <= end) {
            auto p = static_cast<const uint8_t*>(memchr(base + at, kHead[0], end - at - kCodeSize + 1));
            if (!p) break;
            if (isCheck(p)) {
                found = static_cast<DWORD>(p - base);
                hits++;
            }
            at = p - base + 1;
        }
    }
    return hits == 1 ? found : 0;
}

Result patchAt(uint8_t* p) {
    if (memcmp(p + 5, kXorDl, 3) == 0) return kAlready;
    DWORD old = 0;
    if (!VirtualProtect(p + 5, 3, PAGE_EXECUTE_READWRITE, &old)) return kFailed;
    memcpy(p + 5, kXorDl, 3);
    VirtualProtect(p + 5, 3, old, &old);
    FlushInstructionCache(GetCurrentProcess(), p + 5, 3);
    return kPatched;
}

// Safe on any mapped image: an image that goes away while it is read is simply not the title.
Result patchImage(uint8_t* base, size_t size, uint8_t** where) {
    __try {
        if (size < kMinImage) return kNotTitle;
        const IMAGE_NT_HEADERS64* nt = headers(base);
        if (!nt) return kNotTitle;
        DWORD rva = 0;
        if (kKnownRva + kCodeSize <= size && isCheck(base + kKnownRva)) rva = kKnownRva;
        else if (namesTitle(base, size, nt)) rva = findCode(base, size, nt);
        if (!rva) return kNotTitle;
        *where = base + rva;
        return patchAt(base + rva);
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return kNotTitle;
    }
}

bool stillOff(uint8_t* p) {
    __try {
        return !isCheck(p) || memcmp(p + 5, kXorDl, 3) == 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return true;  // unmapped
    }
}

void report(Result r, uint8_t* at) {
    if (r == kPatched) logf(L"archive signature check off at %p", at);
    else if (r == kAlready) logf(L"archive signature check off at %p (already done)", at);
    else logf(L"found the check at %p but could not change it (%lu)", at, GetLastError());
}

// ---- loader notification (ntdll, documented): runs while the image is being mapped, before any of its code ----
struct UStr { USHORT Length, MaximumLength; PWSTR Buffer; };
struct NotifyData { ULONG Flags; const UStr* FullDllName; const UStr* BaseDllName; PVOID DllBase; ULONG SizeOfImage; };
typedef VOID(CALLBACK* NotifyFn)(ULONG, const NotifyData*, PVOID);
typedef LONG(NTAPI* RegisterFn)(ULONG, NotifyFn, PVOID, PVOID*);

VOID CALLBACK onDll(ULONG reason, const NotifyData* d, PVOID) {
    if (reason != 1 || !d) return;
    uint8_t* at = nullptr;
    Result r = patchImage(static_cast<uint8_t*>(d->DllBase), d->SizeOfImage, &at);
    if (r == kPatched || r == kAlready) {
        g_hit = at;
        InterlockedExchange(&g_done, 1);
    }
}

// ---- images in the module list; each module is looked at once ----
HMODULE g_seen[1024];
DWORD g_seenCount = 0;

uint8_t* scanModules() {
    static HMODULE mods[1024];
    DWORD need = 0;
    if (!K32EnumProcessModules(GetCurrentProcess(), mods, sizeof mods, &need)) return nullptr;
    DWORD count = need / sizeof(HMODULE);
    if (count > 1024) count = 1024;
    uint8_t* hit = nullptr;
    for (DWORD i = 0; i < count; i++) {
        bool seen = mods[i] == g_self;
        for (DWORD j = 0; j < g_seenCount && !seen; j++) seen = g_seen[j] == mods[i];
        if (seen) continue;
        MODULEINFO mi = {};
        if (!K32GetModuleInformation(GetCurrentProcess(), mods[i], &mi, sizeof mi)) continue;
        uint8_t* at = nullptr;
        Result r = patchImage(static_cast<uint8_t*>(mi.lpBaseOfDll), mi.SizeOfImage, &at);
        if (r != kNotTitle) {
            report(r, at);
            if (r != kFailed) hit = at;
        }
    }
    memcpy(g_seen, mods, count * sizeof(HMODULE));
    g_seenCount = count;
    return hit;
}

// ---- images a launcher maps by hand, which are in no module list ----
uint8_t* scanMapped() {
    uint8_t* p = nullptr;
    MEMORY_BASIC_INFORMATION mb;
    const DWORD ex = PAGE_EXECUTE_READ | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY;
    while (VirtualQuery(p, &mb, sizeof mb)) {
        auto lo = static_cast<uint8_t*>(mb.BaseAddress);
        if (mb.State == MEM_COMMIT && (mb.Protect & ex) && !(mb.Protect & PAGE_GUARD)) {
            uint8_t* known = static_cast<uint8_t*>(mb.AllocationBase) + kKnownRva;
            __try {
                if (known >= lo && known + kCodeSize <= lo + mb.RegionSize && isCheck(known)) {
                    Result r = patchAt(known);
                    report(r, known);
                    if (r != kFailed) return known;
                }
            } __except (EXCEPTION_EXECUTE_HANDLER) {
            }
        }
        uint8_t* next = lo + mb.RegionSize;
        if (next <= p) break;
        p = next;
    }
    return nullptr;
}

DWORD WINAPI guardThread(LPVOID) {
    uint8_t* hit = nullptr;
    const ULONGLONG start = GetTickCount64();
    ULONGLONG found = 0, lastMapped = 0;
    for (;;) {
        ULONGLONG now = GetTickCount64();
        if (uint8_t* h = g_hit) {
            g_hit = nullptr;
            hit = h;
            logf(L"archive signature check off at %p (as the image was mapped)", h);
        }
        if (uint8_t* h = scanModules()) hit = h;
        if (!hit && now - lastMapped >= 25) {
            lastMapped = now;
            hit = scanMapped();
        }
        if (hit) {
            InterlockedExchange(&g_done, 1);
            if (!found) found = now;
            if (!stillOff(hit)) {
                logf(L"the launcher restored the original code: switching the check off again");
                patchAt(hit);
            }
            if (now - found > 180000) return 0;  // archives are mounted long before this
            Sleep(now - found < 20000 ? 2 : 50);
        } else {
            if (now - start > 600000) {
                logf(L"title image not found: rebuilt archives will be refused");
                return 1;
            }
            Sleep(1);
        }
    }
}

}  // namespace

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID) {
    if (reason != DLL_PROCESS_ATTACH) return TRUE;
    g_self = module;
    DisableThreadLibraryCalls(module);
    // The notification and the thread outlive a plugin reload, so the module must never be unloaded.
    HMODULE pin = nullptr;
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_PIN | GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS,
                       reinterpret_cast<LPCWSTR>(&DllMain), &pin);
    GetModuleFileNameW(module, g_logPath, MAX_PATH);
    const wchar_t* slash = wcsrchr(g_logPath, L'\\');
    wcscpy_s(g_name, slash ? slash + 1 : g_logPath);
    if (wchar_t* dot = wcsrchr(g_logPath, L'.')) wcscpy_s(dot, MAX_PATH - (dot - g_logPath), L".log");
    WIN32_FILE_ATTRIBUTE_DATA fa;
    if (GetFileAttributesExW(g_logPath, GetFileExInfoStandard, &fa) && fa.nFileSizeLow > 65536) DeleteFileW(g_logPath);
    logf(L"rpf_sigoff loaded (v2)");
    if (auto reg = reinterpret_cast<RegisterFn>(GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "LdrRegisterDllNotification"))) {
        PVOID cookie = nullptr;
        reg(0, onDll, nullptr, &cookie);
    }
    if (uint8_t* h = scanModules()) {
        g_done = 1;
        (void)h;
    }
    if (!g_done) logf(L"waiting for the title image");
    if (HANDLE t = CreateThread(nullptr, 0, guardThread, nullptr, 0, nullptr)) CloseHandle(t);
    return TRUE;
}
