// Local change: the round buttons that the macOS Tahoe dock mod shows over a
// window (a layered window of its own) belong in the window's picture too.
void MacGenieDrawLights(HWND hWnd, const RECT& rect, void* bits, int w, int h) {
    HWND lights = NULL;
    while ((lights = FindWindowExW(NULL, lights, L"WindhawkMacTahoeLights", NULL)) != NULL) {
        if (IsWindowVisible(lights) && GetPropW(lights, L"MacLightsFor") == (HANDLE)hWnd) break;
    }
    RECT to, from;
    if (!lights || !GetWindowRect(lights, &to)) return;
    // Real pixels, also in apps that Windows enlarges.
    DPI_AWARENESS_CONTEXT old =
        SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    GetWindowRect(lights, &from);
    const int fw = from.right - from.left, fh = from.bottom - from.top;
    BITMAPINFO bi = {{0}};
    bi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bi.bmiHeader.biWidth = fw;
    bi.bmiHeader.biHeight = -fh;
    bi.bmiHeader.biPlanes = 1;
    bi.bmiHeader.biBitCount = 32;
    void* px = nullptr;
    HDC dc = CreateCompatibleDC(NULL);
    HBITMAP bmp = dc ? CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &px, NULL, 0) : NULL;
    if (bmp && px) {
        HGDIOBJ prev = SelectObject(dc, bmp);
        if (PrintWindow(lights, dc, PW_RENDERFULLCONTENT)) {
            GdiFlush();
            const int tw = to.right - to.left, th = to.bottom - to.top;
            for (int y = 0; y < th; y++) {
                const int dy = to.top - rect.top + y;
                if (dy < 0 || dy >= h) continue;
                for (int x = 0; x < tw; x++) {
                    const int dx = to.left - rect.left + x;
                    if (dx < 0 || dx >= w) continue;
                    const DWORD* at = (DWORD*)px + (y * fh / th) * fw + x * fw / tw;
                    // It leaves a 3 pixel gap there to see the bar's color.
                    DWORD s = *at;
                    if ((s & 0xFFFFFF) == 0) {  // See-through comes as black.
                        s = x > 16 && x < tw - 16 ? at[-4] : 0;
                    }
                    DWORD& d = ((DWORD*)bits)[dy * w + dx];
                    const DWORD a = 255 - (s >> 24);
                    DWORD v = 0;
                    for (int c = 0; c < 32; c += 8) {
                        v |= std::min<DWORD>(255, (s >> c & 255) + (d >> c & 255) * a / 255) << c;
                    }
                    d = v;
                }
            }
        }
        SelectObject(dc, prev);
    }
    if (bmp) DeleteObject(bmp);
    if (dc) DeleteDC(dc);
    SetThreadDpiAwarenessContext(old);
}

// Chrome, Edge, Discord, Firefox and the like draw their whole page themselves: black is
// black there, and a new page only comes a moment after the window shows again.
bool MacPaintsItself(HWND hWnd) {
    WCHAR cls[32] = L"";
    GetClassNameW(hWnd, cls, 32);
    return !wcsncmp(cls, L"Chrome_WidgetWin_", 17) || !wcscmp(cls, L"MozillaWindowClass");
}

// Local change: PrintWindow paints black where a window lets something else through.
// Glass windows get the color of the theme there, so that no dark box flies along.
void MacGenieFillGlass(HWND hWnd, DWORD* px, size_t n) {
    WCHAR cls[32] = L"";
    GetClassNameW(hWnd, cls, 32);
    if (!GetPropW(hWnd, L"TranslucentWindowsBlur") && wcscmp(cls, L"CabinetWClass") != 0) return;
    DWORD light = 0, size = sizeof(light);
    RegGetValueW(HKEY_CURRENT_USER, L"Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize",
                 L"AppsUseLightTheme", RRF_RT_REG_DWORD, nullptr, &light, &size);
    // In Dark mode the glass' own thin tint is nearly black as well.
    const DWORD most = light ? 0 : 16;
    auto bare = [most](DWORD p) {
        return (p & 255) <= most && (p >> 8 & 255) <= most && (p >> 16 & 255) <= most;
    };
    size_t count = 0;
    for (size_t i = 0; i < n; i++) count += bare(px[i]);
    if (count * 10 < n * 3) return;  // It has a background of its own: black is black.
    for (size_t i = 0; i < n; i++) {
        if (bare(px[i])) px[i] = light ? 0xFFF5F5F8 : 0xFF232323;
    }
}

// How round Windows draws its windows: 8 points, or the number of our mod Rounder Windows while that is on.
int MacCornerPoints() {
    DWORD off = 1, r = 8, n = sizeof(DWORD);
    const DWORD how = RRF_RT_REG_DWORD | RRF_SUBKEY_WOW6464KEY;
    const wchar_t key[] = L"SOFTWARE\\Windhawk\\Engine\\Mods\\local@rounder-windows";
    if (RegGetValueW(HKEY_LOCAL_MACHINE, key, L"Disabled", how, nullptr, &off, &n) || off) return 8;
    n = sizeof(DWORD);
    if (RegGetValueW(HKEY_LOCAL_MACHINE, (std::wstring(key) + L"\\Settings").c_str(), L"radius", how, nullptr, &r, &n)) return 26;
    return std::clamp((int)r, 0, 40);
}

// The round corners of a window are see-through.
void MacGenieRoundCorners(HWND hWnd, DWORD* px, int w, int h) {
    int r = (int)(INT_PTR)GetPropW(hWnd, L"MacamMacRound");
    if (!r && !IsZoomed(hWnd)) r = MulDiv(MacCornerPoints(), GetDpiForWindow(hWnd), 96);
    if (r <= 0 || r * 2 > w || r * 2 > h) return;
    for (int y = 0; y < r; y++) {
        for (int x = 0; x < r; x++) {
            // One pixel further in: the outermost one is mixed with the black already.
            const float dx = r - x - 0.5f, dy = r - y - 0.5f;
            const float a = std::clamp(r - 1 + 0.5f - sqrtf(dx * dx + dy * dy), 0.0f, 1.0f);
            if (a >= 1) continue;
            for (DWORD* p : {&px[y * w + x], &px[y * w + w - 1 - x], &px[(h - 1 - y) * w + x],
                             &px[(h - 1 - y) * w + w - 1 - x]}) {
                DWORD v = 0;
                for (int c = 0; c < 32; c += 8) v |= (DWORD)((*p >> c & 255) * a) << c;
                *p = v;
            }
        }
    }
}
