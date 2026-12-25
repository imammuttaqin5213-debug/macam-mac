// Local change: maximize and restore zoom smoothly from the old place to the new
// one, like macOS. Windows skips its own animation for see-through windows, so the
// window is hidden (cloaked), its picture grows on a ghost, then it shows again.
struct MacZoomData { HWND hWnd; RECT from; };

static bool MacZoomCmd(HWND hWnd, bool toMax, bool toNormal) {
    BOOL anim = TRUE;
    SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, &anim, 0);
    if (!anim || (!toMax && !toNormal) || g_unloading.load(std::memory_order_relaxed)) return false;
    if (!IsWindowVisible(hWnd) || IsIconic(hWnd) || GetAncestor(hWnd, GA_ROOT) != hWnd) return false;
    if (toMax == !!IsZoomed(hWnd) || GetPropW(hWnd, L"MacZoomBusy")) return false;
    return ShouldAnimateMinimizeRestore(hWnd) && !MacGenieIsExcluded(hWnd);
}

static void MacZoomEnd(HWND hWnd) {
    if (!RemovePropW(hWnd, L"MacZoomBusy")) return;
    MacGenieSetCloak(hWnd, FALSE);
    MacGenieSetDwmTransitions(hWnd, TRUE);
}

static DWORD WINAPI MacZoomThread(LPVOID param) {
    MacZoomData d = *(MacZoomData*)param;
    delete (MacZoomData*)param;
    HWND h = d.hWnd;
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    Sleep(40);   // Let the window paint at its new size.
    RECT wr{}, to{};
    if (IsWindow(h) && !IsIconic(h) && GetWindowRect(h, &wr) &&
        SUCCEEDED(DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, &to, sizeof(to)))) {
        MONITORINFO mi{sizeof(mi)};
        if (IsZoomed(h) && GetMonitorInfoW(MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST), &mi)) {
            IntersectRect(&to, &to, &mi.rcWork);
        }
        const int ww = wr.right - wr.left, wh = wr.bottom - wr.top;
        const int tw = to.right - to.left, th = to.bottom - to.top;
        const int fw = d.from.right - d.from.left, fh = d.from.bottom - d.from.top;
        if (ww > 0 && wh > 0 && tw > 0 && th > 0 && fw > 0 && fh > 0) {
            HDC screen = GetDC(nullptr);
            BITMAPINFO bi{};
            bi.bmiHeader = {sizeof(BITMAPINFOHEADER), ww, -wh, 1, 32};
            void *bits = nullptr, *seen = nullptr;
            HBITMAP snap = CreateDIBSection(screen, &bi, DIB_RGB_COLORS, &seen, nullptr, 0);
            bi.bmiHeader.biWidth = std::max(tw, fw);
            bi.bmiHeader.biHeight = -std::max(th, fh);
            HBITMAP frame = CreateDIBSection(screen, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
            HDC snapDC = CreateCompatibleDC(screen), frameDC = CreateCompatibleDC(screen);
            HWND ghost = snap && frame ? CreateWindowExW(
                WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
                L"Static", L"", WS_POPUP, 0, 0, 1, 1, nullptr, nullptr, nullptr, nullptr) : nullptr;
            if (ghost) {
                HGDIOBJ o1 = SelectObject(snapDC, snap), o2 = SelectObject(frameDC, frame);
                PrintWindow(h, snapDC, PW_RENDERFULLCONTENT);
                GdiFlush();
                MacGenieFillGlass(h, (DWORD*)seen, (size_t)ww * wh);
                SetStretchBltMode(frameDC, COLORONCOLOR);
                LARGE_INTEGER f, t0, t;
                QueryPerformanceFrequency(&f);
                QueryPerformanceCounter(&t0);
                for (bool first = true, last = false; !last; first = false) {
                    QueryPerformanceCounter(&t);
                    double k = (double)(t.QuadPart - t0.QuadPart) / f.QuadPart / 0.24;
                    if (k >= 1) { k = 1; last = true; }
                    const double e = 1 - (1 - k) * (1 - k) * (1 - k);   // Ease out.
                    auto mix = [&](LONG a, LONG b) { return (LONG)(a + (b - a) * e + 0.5); };
                    RECT r{mix(d.from.left, to.left), mix(d.from.top, to.top),
                           mix(d.from.right, to.right), mix(d.from.bottom, to.bottom)};
                    SIZE sz{std::max(1L, r.right - r.left), std::max(1L, r.bottom - r.top)};
                    StretchBlt(frameDC, 0, 0, sz.cx, sz.cy, snapDC, to.left - wr.left, to.top - wr.top,
                               tw, th, SRCCOPY);
                    POINT pos{r.left, r.top}, src{0, 0};
                    UpdateLayeredWindow(ghost, screen, &pos, &sz, frameDC, &src, 0, nullptr, ULW_OPAQUE);
                    if (first) ShowWindow_Original(ghost, SW_SHOWNOACTIVATE);
                    if (!last) Sleep(7);
                }
                MacZoomEnd(h);
                Sleep(30);   // The window is back on screen before the ghost goes.
                SelectObject(snapDC, o1);
                SelectObject(frameDC, o2);
                DestroyWindow_Original(ghost);
            }
            DeleteDC(snapDC);
            DeleteDC(frameDC);
            if (snap) DeleteObject(snap);
            if (frame) DeleteObject(frame);
            ReleaseDC(nullptr, screen);
        }
    }
    MacZoomEnd(h);
    return 0;
}

// Runs act (the real maximize or restore) with the window hidden, then zooms.
template <class F>
static auto MacZoom(HWND hWnd, F act) -> decltype(act()) {
    MacZoomData* d = new MacZoomData{hWnd, {}};
    DPI_AWARENESS_CONTEXT old = SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    const bool known = SUCCEEDED(DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, &d->from, sizeof(d->from)));
    if (old) SetThreadDpiAwarenessContext(old);
    if (!known) {
        delete d;
        return act();
    }
    SetPropW(hWnd, L"MacZoomBusy", (HANDLE)1);
    MacGenieSetDwmTransitions(hWnd, FALSE);
    MacGenieSetCloak(hWnd, TRUE);
    auto res = act();
    if (!MacGenieSpawnWorker(MacZoomThread, d)) {
        delete d;
        MacZoomEnd(hWnd);
    }
    return res;
}

