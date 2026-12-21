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
