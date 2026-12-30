// ==WindhawkMod==
// @id              rounder-windows
// @name            Rounder Windows
// @description     Gives every window that doesn't fill the screen the large round corners of macOS
// @version         1.1.0
// @author          Macam Mac
// @include         dwm.exe
// @architecture    x86-64
// ==/WindhawkMod==

// ==WindhawkModReadme==
/*
# Rounder Windows

Windows 11 cuts the corners of a window with a radius of 8. This mod gives every window that has
a title bar or can be resized another radius, so all four corners are as round as those of a Mac
app. Windows itself still draws them, so they stay smooth and move along when a window grows or
shrinks. Windows that fill the screen keep straight corners; menus and tooltips keep their small ones.

The corners are drawn by `dwm.exe`, which Windhawk leaves alone by default: add `dwm.exe` to the
process inclusion list in Windhawk's advanced settings. When the code of Windows looks
different from what the mod expects, for example after an update, the mod changes nothing.
*/
// ==/WindhawkModReadme==

// ==WindhawkModSettings==
/*
- radius: 26
  $name: Radius
  $description: 26 is macOS 26 Tahoe, 16 is macOS 27, 10 is Sequoia, 8 is Windows 11 itself
*/
// ==/WindhawkModSettings==

#include <windows.h>
#include <windhawk_api.h>
#include <cstdint>
#include <cstring>

float g_radius = 26;
int g_data = 0;   // Where a CTopLevelWindow keeps its CWindowData.
const int kHwnd = 40;   // Where that keeps the window's handle.

using Radius_t = float (*)(BYTE* self);
Radius_t Radius_Original;
float Radius_Hook(BYTE* self) {
    const float r = Radius_Original(self);
    BYTE* data = r == 8 ? *(BYTE**)(self + g_data) : nullptr;
    HWND h = data ? *(HWND*)(data + kHwnd) : nullptr;
    if (!h || !IsWindow(h)) return r;
    const LONG style = GetWindowLongW(h, GWL_STYLE);
    return (style & WS_CAPTION) == WS_CAPTION || (style & WS_THICKFRAME) ? g_radius : r;
}

// CTopLevelWindow::GetRadiusFromCornerStyle, known by its code. The function it calls first tells where the data is.
BYTE* FindRadius(HMODULE m) {
    auto nt = (IMAGE_NT_HEADERS*)((BYTE*)m + ((IMAGE_DOS_HEADER*)m)->e_lfanew);
    auto s = IMAGE_FIRST_SECTION(nt);
    BYTE *text = (BYTE*)m + s->VirtualAddress, *end = text + s->Misc.VirtualSize - 128, *hit = nullptr;
    for (BYTE* b = text; b < end; b++) {
        if (memcmp(b, "\x48\x83\xEC\x38\x0F\x29\x74\x24\x20\x0F\x57\xF6\xE8", 13) ||
            memcmp(b + 17, "\x83\xE8\x02\x74", 4) || memcmp(b + 22, "\x83\xE8\x01\x74", 4) ||
            memcmp(b + 27, "\x83\xF8\x01\x74", 4)) {
            continue;
        }
        if (hit) return nullptr;   // Two such places: not sure, so nothing is changed.
        hit = b;
        BYTE* kind = b + 17 + *(int32_t*)(b + 13);
        if (kind < text || kind > end) return nullptr;
        // mov rax,[rbx+data] / mov eax,[rax+184]: the kind of corner that the app asked for.
        for (int i = 0; i < 64; i++) {
            if (!memcmp(kind + i, "\x48\x8B\x83", 3) && !memcmp(kind + i + 7, "\x8B\x80\xB8\x00\x00\x00", 6)) {
                g_data = *(int32_t*)(kind + i + 3);
                break;
            }
        }
    }
    return g_data > 0 && g_data < 2048 ? hit : nullptr;
}

void ReadRadius() {
    const int r = Wh_GetIntSetting(L"radius");
    g_radius = (float)(r < 0 ? 0 : r > 40 ? 40 : r);
}

BOOL Wh_ModInit() {
    HMODULE m = GetModuleHandleW(L"uDWM.dll");
    BYTE* f = m ? FindRadius(m) : nullptr;
    if (!f) {
        Wh_Log(L"This version of Windows is different; nothing is changed");
        return FALSE;
    }
    ReadRadius();
    return Wh_SetFunctionHook((void*)f, (void*)Radius_Hook, (void**)&Radius_Original);
}

void Wh_ModSettingsChanged() { ReadRadius(); }
