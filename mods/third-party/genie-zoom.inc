// Local change: maximize and restore zoom smoothly from the old place to the new
// one, like macOS. Windows skips its own animation for see-through windows, so the
// window is hidden (cloaked), its picture grows on a ghost, then it shows again.
struct MacZoomData {
    HWND hWnd = nullptr;
    RECT from{};
    std::vector<DWORD> old;
    HANDLE up = CreateEventW(nullptr, TRUE, FALSE, nullptr);     // The picture covers the window.
    HANDLE done = CreateEventW(nullptr, TRUE, FALSE, nullptr);   // The window has its new size.
    ~MacZoomData() {
        if (up) CloseHandle(up);
        if (done) CloseHandle(done);
    }
};
using MacZoomShared = std::shared_ptr<MacZoomData>;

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
    const MacZoomShared d = *(MacZoomShared*)param;
    delete (MacZoomShared*)param;
    HWND h = d->hWnd;
    const RECT from = d->from;
    const int fw = from.right - from.left, fh = from.bottom - from.top;
    SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    HDC screen = GetDC(nullptr);
    HDC frameDC = CreateCompatibleDC(screen);
    HGDIOBJ was = nullptr;
    HBITMAP frame = nullptr;
    DWORD* bits = nullptr;
    int fullW = 0;
    auto canvas = [&](int w, int ht) {
        BITMAPINFO bi{};
        bi.bmiHeader = {sizeof(BITMAPINFOHEADER), w, -ht, 1, 32};
        HBITMAP next = CreateDIBSection(screen, &bi, DIB_RGB_COLORS, (void**)&bits, nullptr, 0);
        if (!next) return false;
        HGDIOBJ prev = SelectObject(frameDC, next);
        if (frame) DeleteObject(frame);
        else was = prev;
        frame = next;
        fullW = w;
        return true;
    };
    HWND ghost = CreateWindowExW(
        WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
        L"Static", L"", WS_POPUP, 0, 0, 1, 1, nullptr, nullptr, nullptr, nullptr);
    auto show = [&](RECT r) {
        POINT pos{r.left, r.top}, src{0, 0};
        SIZE sz{r.right - r.left, r.bottom - r.top};
        BLENDFUNCTION bf{AC_SRC_OVER, 0, 255, AC_SRC_ALPHA};
        UpdateLayeredWindow(ghost, screen, &pos, &sz, frameDC, &src, 0, &bf, ULW_ALPHA);
    };
    // Its picture lies over the window before that is hidden, so it is never gone.
    const bool covered = ghost && !d->old.empty() && canvas(fw, fh);
    if (covered) {
        memcpy(bits, d->old.data(), d->old.size() * 4);
        show(from);
        ShowWindow_Original(ghost, SW_SHOWNOACTIVATE);
        DwmFlush();
    }
    SetEvent(d->up);
    WaitForSingleObject(d->done, 3000);
    const bool own = MacPaintsItself(h) && covered;   // Its new page isn't drawn yet: the old one stretches.
    if (!own) Sleep(25);   // Let the window paint at its new size.
    RECT wr{}, to{};
    if (ghost && IsWindow(h) && !IsIconic(h) && GetWindowRect(h, &wr) &&
        SUCCEEDED(DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, &to, sizeof(to)))) {
        MONITORINFO mi{sizeof(mi)};
        if (IsZoomed(h) && GetMonitorInfoW(MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST), &mi)) {
            IntersectRect(&to, &to, &mi.rcWork);
        }
        const int tw = to.right - to.left, th = to.bottom - to.top;
        std::vector<DWORD> now((size_t)std::max(0, tw) * std::max(0, th));
        if (tw > 7 && th > 7 && fw > 0 && fh > 0 && (own || MacPrint(h, to, now.data())) &&
            canvas(std::max(tw, fw), std::max(th, fh))) {
            if (!own) MacGenieRoundCorners(h, now.data(), tw, th);
            std::vector<MacPic> pics, olds;
            if (!own) pics = MacHalves(now.data(), tw, th);
            if (covered) olds = MacHalves(d->old.data(), fw, fh);
            std::vector<DWORD> line(fullW);
            // Getting small: round corners all the way.
            const int round = IsZoomed(h) ? 0 : MulDiv(MacCornerPoints(), GetDpiForWindow(h), 96);
            const double start = MacNow();
            for (bool first = true, last = false; !last; first = false) {
                const double k = first ? 0 : std::min((MacNow() - start) / 240, 1.0);
                last = k >= 1;
                const double e = 1 - (1 - k) * (1 - k) * (1 - k);   // Ease out.
                auto mix = [&](LONG a, LONG b) { return (LONG)floor(a + (b - a) * e + 0.5); };
                const RECT r{mix(from.left, to.left), mix(from.top, to.top), mix(from.right, to.right), mix(from.bottom, to.bottom)};
                const int sw = std::max(1L, r.right - r.left), sh = std::max(1L, r.bottom - r.top);
                const int part = own ? 0 : !covered ? 256 : (int)(std::min(1.0, k * 2) * 256);   // From the old page to the new one.
                for (int y = 0; y < sh; y++) {
                    DWORD* row = bits + (size_t)y * fullW;
                    const float v = (y + 0.5f) / sh;
                    if (part > 0) MacRow(row, sw, 0, (float)sw, pics, v, (float)th / sh, 1);
                    if (part >= 256) continue;
                    DWORD* old = part > 0 ? line.data() : row;
                    MacRow(old, sw, 0, (float)sw, olds, v, (float)fh / sh, 1);
                    if (part > 0) for (int x = 0; x < sw; x++) row[x] = MacFade(row[x], part) + MacFade(old[x], 256 - part);
                }
                const int c = std::min({round, sw / 2, sh / 2});
                for (int y = 0; y < c; y++) {
                    for (int x = 0; x < c; x++) {
                        const int in = (int)(std::clamp(c + 0.5f - hypotf(c - x - 0.5f, c - y - 0.5f), 0.0f, 1.0f) * 256);
                        if (in >= 256) break;
                        for (int yy : {y, sh - 1 - y}) {
                            for (int xx : {x, sw - 1 - x}) {
                                DWORD& p = bits[(size_t)yy * fullW + xx];
                                p = MacFade(p, in);
                            }
                        }
                    }
                }
                show({r.left, r.top, r.left + sw, r.top + sh});
                if (first && !covered) ShowWindow_Original(ghost, SW_SHOWNOACTIVATE);
                DwmFlush();
            }
            MacZoomEnd(h);
            MacDrawn(h, to);
            DwmFlush();
            MacFadeOut(ghost);
        }
    }
    MacZoomEnd(h);
    if (ghost) DestroyWindow_Original(ghost);
    if (was) SelectObject(frameDC, was);
    if (frame) DeleteObject(frame);
    DeleteDC(frameDC);
    ReleaseDC(nullptr, screen);
    return 0;
}

// A window that gets small again becomes a rectangle lying down, like a macOS app: 960 x 640 points
// in the middle of the screen. One that already has such a shape keeps its size and only goes to the middle.
static void MacLieDown(HWND hWnd) {
    if (IsZoomed(hWnd) || IsIconic(hWnd) || !(GetWindowLongPtrW(hWnd, GWL_STYLE) & WS_THICKFRAME)) return;
    DPI_AWARENESS_CONTEXT old = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(hWnd));
    RECT r{};
    MONITORINFO mi{sizeof(mi)};
    if (GetWindowRect(hWnd, &r) && GetMonitorInfoW(MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST), &mi)) {
        const RECT& a = mi.rcWork;
        const int aw = a.right - a.left, ah = a.bottom - a.top, w = r.right - r.left, h = r.bottom - r.top;
        int nw = w, nh = h;
        if (w * 5 < h * 6 || h * 100 > ah * 90 || w * 100 > aw * 95) {
            nh = std::min({MulDiv(640, GetDpiForWindow(hWnd), 96), ah * 84 / 100, aw * 84 / 100 * 2 / 3});
            nw = nh * 3 / 2;
        }
        SetWindowPos(hWnd, nullptr, a.left + (aw - nw) / 2, a.top + (ah - nh) / 2, nw, nh, SWP_NOZORDER | SWP_NOACTIVATE);
    }
    if (old) SetThreadDpiAwarenessContext(old);
}

// Runs act (the real maximize or restore) with the window hidden, then zooms.
template <class F>
static auto MacZoom(HWND hWnd, F act) -> decltype(act()) {
    const MacZoomShared d = std::make_shared<MacZoomData>();
    d->hWnd = hWnd;
    DPI_AWARENESS_CONTEXT old = SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    const bool known = SUCCEEDED(DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, &d->from, sizeof(d->from)));
    const int w = d->from.right - d->from.left, h = d->from.bottom - d->from.top;
    if (known && w > 7 && h > 7) {
        d->old.resize((size_t)w * h);
        auto print = [&] { return MacPrint(hWnd, d->from, d->old.data()); };
        if (MacSeen(hWnd, d->from, d->old.data(), w, h, print)) MacGenieRoundCorners(hWnd, d->old.data(), w, h);
        else d->old.clear();
    }
    if (old) SetThreadDpiAwarenessContext(old);
    const bool big = IsZoomed(hWnd);
    if (!known) return act();
    SetPropW(hWnd, L"MacZoomBusy", (HANDLE)1);
    MacGenieSetDwmTransitions(hWnd, FALSE);
    MacZoomShared* mine = new MacZoomShared(d);
    const bool runs = MacGenieSpawnWorker(MacZoomThread, mine);
    if (runs) {
        WaitForSingleObject(d->up, 300);
        MacGenieSetCloak(hWnd, TRUE);
    } else {
        delete mine;
    }
    auto res = act();
    if (big) MacLieDown(hWnd);
    SetEvent(d->done);
    if (!runs) MacZoomEnd(hWnd);
    return res;
}

