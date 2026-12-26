// Local change: the genie and the zoom drawn row by row on the processor instead of as
// 4096 shapes, one picture for every picture of the screen, in the colors of the screen.
#include <emmintrin.h>

struct MacPic { int w = 0, h = 0; const DWORD* px = nullptr; std::vector<DWORD> own; };

// The picture and its halves: from a half-size one, a small window doesn't shimmer.
static std::vector<MacPic> MacHalves(const DWORD* px, int w, int h) {
    std::vector<MacPic> all(1);
    all[0].w = w; all[0].h = h; all[0].px = px;
    while (all.size() < 6 && all.back().w > 7 && all.back().h > 7) {
        const MacPic& a = all.back();
        MacPic b;
        b.w = a.w / 2; b.h = a.h / 2;
        b.own.resize((size_t)b.w * b.h);
        for (int y = 0; y < b.h; y++) {
            const DWORD *p = a.px + (size_t)y * 2 * a.w, *q = p + a.w;
            DWORD* d = b.own.data() + (size_t)y * b.w;
            for (int x = 0; x < b.w; x++, p += 2, q += 2) {
                const DWORD m = (p[0] | q[0]) - (((p[0] ^ q[0]) & 0xFEFEFEFE) >> 1);
                const DWORD n = (p[1] | q[1]) - (((p[1] ^ q[1]) & 0xFEFEFEFE) >> 1);
                d[x] = (m & n) + (((m ^ n) & 0xFEFEFEFE) >> 1);
            }
        }
        b.px = b.own.data();
        all.push_back(std::move(b));
        all.back().px = all.back().own.data();
    }
    return all;
}

static DWORD MacFade(DWORD p, int c) {   // c: 0 to 256.
    return ((p & 0xFF00FF) * c >> 8 & 0xFF00FF) | ((p >> 8 & 0xFF00FF) * c & 0xFF00FF00);
}

// One row of the screen: the picture's row v (0 to 1) between xl and xr.
static void MacRow(DWORD* dst, int width, float xl, float xr, const std::vector<MacPic>& pics,
                   float v, float rowsPerRow, float cover) {
    const int x0 = std::max(0, (int)floorf(xl)), x1 = std::min(width, (int)ceilf(xr));
    if (xr - xl < 0.5f || x1 <= x0 || cover <= 0) return;
    float du = pics[0].w / (xr - xl);
    size_t level = 0;
    for (float s = std::min(du, rowsPerRow); s > 1.6f && level + 1 < pics.size(); s /= 2) level++;
    const MacPic& pic = pics[level];
    const float k = 1.0f / (1 << level);
    du *= k;
    const float fv = std::clamp(v * pics[0].h * k - 0.5f, 0.0f, (float)pic.h - 1);
    const int iv = (int)fv;
    const int fy = (int)((fv - iv) * 128 + 0.5f);
    const DWORD* a = pic.px + (size_t)iv * pic.w;
    const DWORD* b = iv + 1 < pic.h ? a + pic.w : a;
    const float u0 = (x0 + 0.5f - xl) * du - 0.5f;
    if (level == 0 && fy == 0 && fabsf(du - 1) < 1e-4f && fabsf(u0 - roundf(u0)) < 0.01f && u0 > -0.01f) {
        memcpy(dst + x0, a + (int)roundf(u0), (size_t)std::min(x1 - x0, pic.w - (int)roundf(u0)) * 4);
    } else {
        int u = (int)(u0 * 65536), step = (int)(du * 65536);
        const __m128i zero = _mm_setzero_si128(), wy = _mm_set1_epi16((short)fy);
        const int last = pic.w - 2;
        for (int x = x0; x < x1; x++, u += step) {
            int i = u >> 16, f = (u & 0xFFFF) >> 9;
            if (i < 0) i = 0, f = 0;
            else if (i > last) i = last, f = 128;
            __m128i p = _mm_unpacklo_epi8(_mm_loadl_epi64((const __m128i*)(a + i)), zero);
            __m128i q = _mm_unpacklo_epi8(_mm_loadl_epi64((const __m128i*)(b + i)), zero);
            p = _mm_add_epi16(p, _mm_srai_epi16(_mm_mullo_epi16(_mm_sub_epi16(q, p), wy), 7));
            q = _mm_unpackhi_epi64(p, p);
            p = _mm_add_epi16(p, _mm_srai_epi16(_mm_mullo_epi16(_mm_sub_epi16(q, p), _mm_set1_epi16((short)f)), 7));
            dst[x] = (DWORD)_mm_cvtsi128_si32(_mm_packus_epi16(p, p));
        }
    }
    // Smooth edges.
    if (cover < 1) for (int x = x0; x < x1; x++) dst[x] = MacFade(dst[x], (int)(cover * 256));
    if (xl > x0) dst[x0] = MacFade(dst[x0], (int)((x0 + 1 - xl) * 256));
    if (xr < x1 && x1 - 1 > x0) dst[x1 - 1] = MacFade(dst[x1 - 1], (int)((xr - x1 + 1) * 256));
}

// Puts only what changed on the screen.
static void MacShow(HWND ghost, HDC screen, HDC from, POINT at, SIZE size, RECT dirty) {
    POINT zero{0, 0};
    BLENDFUNCTION bf{AC_SRC_OVER, 0, 255, AC_SRC_ALPHA};
    UPDATELAYEREDWINDOWINFO i{sizeof(i), screen, &at, &size, from, &zero, 0, &bf, ULW_ALPHA, &dirty};
    UpdateLayeredWindowIndirect(ghost, &i);
}

static double MacNow() {
    LARGE_INTEGER t, f;
    QueryPerformanceCounter(&t);
    QueryPerformanceFrequency(&f);
    return t.QuadPart * 1000.0 / f.QuadPart;
}

// The whole genie. False: a dock at the side of the screen keeps the engine from before.
static bool MacSmoothGenie(MacGenieAnimData* data, const Geometry& win, const Geometry& icon, POINT at, SIZE size,
                           HWND ghost, HDC screen, HDC mem, DWORD* bits) {
    if (data->dock.edge == 2 || data->dock.edge == 3) return false;
    const std::vector<MacPic> pics = MacHalves((const DWORD*)data->pBits, data->width, data->height);
    RECT before{0, 0, size.cx, size.cy};
    bool first = true;
    const double start = MacNow();
    for (bool last = false; !last;) {
        const double p = first ? 0 : std::min((MacNow() - start) / data->durationMs, 1.0);
        last = p >= 1 || g_unloading.load(std::memory_order_relaxed);
        const float e = (float)(p * p * (3 - 2 * p)), t = data->isRising ? 1 - e : e;
        float x, top, bottom;
        CalculateLampVertex(0, 0, t, win, icon, &x, &top);
        CalculateLampVertex(0, 1, t, win, icon, &x, &bottom);
        top -= at.y; bottom -= at.y;
        if (bottom - top >= 2 || first) {
            for (LONG y = before.top; y < before.bottom; y++) memset(bits + (size_t)y * size.cx + before.left, 0, (size_t)(before.right - before.left) * 4);
            RECT now{size.cx, std::max(0L, (LONG)floorf(top)), 0, std::min(size.cy, (LONG)ceilf(bottom))};
            const float tall = std::max(bottom - top, 1.0f);
            for (LONG y = now.top; y < now.bottom; y++) {
                const float ty = std::clamp((y + 0.5f - top) / tall, 0.0f, 1.0f);
                float xl, xr, none;
                CalculateLampVertex(0, ty, t, win, icon, &xl, &none);
                CalculateLampVertex(1, ty, t, win, icon, &xr, &none);
                xl -= at.x; xr -= at.x;
                MacRow(bits + (size_t)y * size.cx, size.cx, xl, xr, pics, ty, data->height / tall,
                       std::min(1.0f, std::min(y + 1 - top, bottom - y)));
                now.left = std::min(now.left, std::max(0L, (LONG)floorf(xl)));
                now.right = std::max(now.right, std::min(size.cx, (LONG)ceilf(xr)));
            }
            if (now.right <= now.left || now.bottom <= now.top) now = {0, 0, 1, 1};
            RECT dirty;
            UnionRect(&dirty, &now, &before);
            before = now;
            MacShow(ghost, screen, mem, at, size, dirty);
            PlaceGenieFrame(ghost, data->dock, first);
        }
        DwmFlush();   // One picture for every picture of the screen.
        if (first && data->hFirstFrameShown) SetEvent(data->hFirstFrameShown);
        first = false;
    }
    return true;
}

// The window's own picture of its part "part" of the screen, without what shows through it.
static bool MacPrint(HWND h, const RECT& part, DWORD* px) {
    RECT wr{};
    if (!GetWindowRect(h, &wr)) return false;
    const int ww = wr.right - wr.left, wh = wr.bottom - wr.top, w = part.right - part.left, ph = part.bottom - part.top;
    HDC screen = GetDC(nullptr), dc = CreateCompatibleDC(screen);
    BITMAPINFO bi{};
    bi.bmiHeader = {sizeof(BITMAPINFOHEADER), ww, -wh, 1, 32};
    void* bits = nullptr;
    HBITMAP bmp = CreateDIBSection(screen, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
    bool ok = false;
    if (dc && bmp) {
        HGDIOBJ was = SelectObject(dc, bmp);
        ok = PrintWindow(h, dc, PW_RENDERFULLCONTENT);
        GdiFlush();
        for (int y = 0; ok && y < ph; y++) {
            for (int x = 0; x < w; x++) {
                const int sx = x + part.left - wr.left, sy = y + part.top - wr.top;
                px[(size_t)y * w + x] = sx < 0 || sy < 0 || sx >= ww || sy >= wh ? 0 : ((DWORD*)bits)[(size_t)sy * ww + sx] | 0xFF000000;
            }
        }
        SelectObject(dc, was);
        if (ok && !MacPaintsItself(h)) MacGenieFillGlass(h, px, (size_t)w * ph);
    }
    if (bmp) DeleteObject(bmp);
    if (dc) DeleteDC(dc);
    ReleaseDC(nullptr, screen);
    return ok;
}

// Waits, under the ghost, until such a window really shows its page (see MacPaintsItself).
static void MacPainted(HWND h, const RECT& part, const DWORD* shown) {
    if (!MacPaintsItself(h)) return;
    const int w = part.right - part.left, ht = part.bottom - part.top;
    std::vector<DWORD> px((size_t)w * ht);
    const double start = MacNow();
    while (MacNow() - start < 500 && !g_unloading.load(std::memory_order_relaxed)) {
        DwmFlush();
        if (!MacPrint(h, part, px.data())) return;
        size_t n = 0, off = 0;
        for (int y = ht / 20; y < ht; y += 11) {
            for (int x = w / 20; x < w; x += 11, n++) {
                const DWORD a = px[(size_t)y * w + x], b = shown[(size_t)y * w + x];
                int d = 0;
                for (int c = 0; c < 24; c += 8) d += abs((int)(a >> c & 255) - (int)(b >> c & 255));
                off += d > 90;
            }
        }
        if (off * 5 < n) break;   // A video or a cursor may differ, not the page.
    }
    DwmFlush();
}

// The same after a new size, when the page to come isn't known: until it stays as it is.
static void MacDrawn(HWND h, const RECT& part) {
    if (!MacPaintsItself(h)) return;
    const size_t n = (size_t)(part.right - part.left) * (part.bottom - part.top);
    std::vector<DWORD> was(n), px(n);
    const double start = MacNow();
    for (int same = 0; same < 2 && MacNow() - start < 400 && !g_unloading.load(std::memory_order_relaxed);) {
        Sleep(20);
        if (!MacPrint(h, part, px.data())) return;
        size_t off = 0, black = 0;
        for (size_t i = 0; i < n; i += 97) {
            off += px[i] != was[i];
            black += !(px[i] & 0xFFFFFF);
        }
        same = off * 97 * 50 < n && black * 97 * 2 < n ? same + 1 : 0;
        px.swap(was);
    }
}

// The real window is there again: its picture goes softly, so nothing jumps.
static void MacFadeOut(HWND ghost) {
    const double start = MacNow();
    for (double p = 0; p < 1 && !g_unloading.load(std::memory_order_relaxed);) {
        DwmFlush();
        p = std::min((MacNow() - start) / 110, 1.0);
        BLENDFUNCTION bf{AC_SRC_OVER, 0, (BYTE)(255 * (1 - p)), AC_SRC_ALPHA};
        UpdateLayeredWindow(ghost, nullptr, nullptr, nullptr, nullptr, nullptr, 0, &bf, ULW_ALPHA);
    }
}

// ---- The colors of the screen ----

// What the see-through side of a Mac app lets through: its place and its film come with the
// window (side margin, film's alpha, width and film's color). Text on it lets nothing through.
static void MacGlassOver(HWND hWnd, const RECT& rect, DWORD* px, int w, int h) {
    const unsigned long long g = (ULONG_PTR)GetPropW(hWnd, L"MacamMacGlass");
    const int m = g & 0xFF, film = g >> 8 & 0xFF, right = std::min<int>(w, m + (int)(g >> 16 & 0xFFFF));
    if (!g || right <= m) return;
    int tone = 0;
    for (int c = 32; c < 56; c += 8) tone += (int)(g >> c & 255);
    tone = std::clamp(tone * film / 255, 1, 764);   // The film as it is over black.
    HDC screen = GetDC(nullptr), dc = CreateCompatibleDC(screen);
    BITMAPINFO bi{};
    bi.bmiHeader = {sizeof(BITMAPINFOHEADER), right, -h, 1, 32};
    void* bits = nullptr;
    HBITMAP bmp = CreateDIBSection(screen, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
    if (dc && bmp) {
        HGDIOBJ was = SelectObject(dc, bmp);
        if (BitBlt(dc, 0, 0, right, h, screen, rect.left, rect.top, SRCCOPY)) {
            GdiFlush();
            for (int y = m; y < h - m; y++) {
                for (int x = m; x < right; x++) {
                    DWORD& p = px[y * w + x];
                    const int sum = (int)((p & 255) + (p >> 8 & 255) + (p >> 16 & 255));
                    const int part = sum < tone ? sum * 256 / tone : (765 - sum) * 256 / (765 - tone);
                    const DWORD b = MacFade(((DWORD*)bits)[y * right + x], (255 - film) * part / 255);
                    p = 0xFF000000 | (DWORD)_mm_cvtsi128_si32(_mm_adds_epu8(_mm_cvtsi32_si128((int)p), _mm_cvtsi32_si128((int)b)));
                }
            }
        }
        SelectObject(dc, was);
    }
    if (bmp) DeleteObject(bmp);
    if (dc) DeleteDC(dc);
    ReleaseDC(nullptr, screen);
}

// What lies over the window, in its own coordinates. Its buttons belong to it.
static std::vector<RECT> MacCovers(HWND hWnd, const RECT& rect) {
    std::vector<RECT> all;
    for (HWND a = GetWindow(hWnd, GW_HWNDPREV); a; a = GetWindow(a, GW_HWNDPREV)) {
        RECT r;
        if (!IsWindowVisible(a) || IsIconic(a) || MacGenieIsCloaked(a) || GetPropW(a, L"MacLightsFor") == (HANDLE)hWnd ||
            !GetWindowRect(a, &r)) continue;
        const int n = (int)(INT_PTR)GetPropW(a, L"MacamMacInset");   // Empty edge around a Mac app.
        InflateRect(&r, -n, -n);
        if (!IntersectRect(&r, &r, &rect)) continue;
        OffsetRect(&r, -rect.left, -rect.top);
        all.push_back(r);
    }
    return all;
}

// The window as it is on the screen now, with all that shows through it. Where something
// lies over it, its own picture (print) in the color that the glass has beside that spot.
// False: too little of it is to be seen.
template <class F>
static bool MacSeen(HWND hWnd, const RECT& rect, DWORD* px, int w, int h, F print) {
    const std::vector<RECT> over = MacCovers(hWnd, rect);
    std::vector<char> hidden((size_t)w * h, 0);
    RECT desk{GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN), 0, 0};
    desk.right = desk.left + GetSystemMetrics(SM_CXVIRTUALSCREEN);
    desk.bottom = desk.top + GetSystemMetrics(SM_CYVIRTUALSCREEN);
    OffsetRect(&desk, -rect.left, -rect.top);
    size_t gone = 0;
    for (int y = 0; y < h; y++) {
        char* row = hidden.data() + (size_t)y * w;
        for (const RECT& r : over) if (y >= r.top && y < r.bottom) memset(row + r.left, 1, r.right - r.left);
        if (y < desk.top || y >= desk.bottom) memset(row, 1, w);
        if (desk.left > 0) memset(row, 1, std::min<LONG>(w, desk.left));
        if (desk.right < w) memset(row + std::max(0L, desk.right), 1, w - std::max(0L, desk.right));
        for (int x = 0; x < w; x++) gone += row[x];
    }
    if (gone * 2 > (size_t)w * h) return false;
    HDC screen = GetDC(nullptr), dc = CreateCompatibleDC(screen);
    BITMAPINFO bi{};
    bi.bmiHeader = {sizeof(BITMAPINFOHEADER), w, -h, 1, 32};
    void* bits = nullptr;
    HBITMAP bmp = CreateDIBSection(screen, &bi, DIB_RGB_COLORS, &bits, nullptr, 0);
    bool ok = false;
    if (dc && bmp) {
        HGDIOBJ was = SelectObject(dc, bmp);
        ok = BitBlt(dc, 0, 0, w, h, screen, rect.left, rect.top, SRCCOPY) && (!gone || print());
        GdiFlush();
        SelectObject(dc, was);
    }
    if (ok) {
        const DWORD* seen = (const DWORD*)bits;
        if (!gone) {
            for (size_t i = 0; i < (size_t)w * h; i++) px[i] = seen[i] | 0xFF000000;
        } else {
            for (int x = 0; x < w; x++) {
                int add[3]{};
                bool known = false;
                int wait = 0;   // Rows at the top that need the color from below.
                auto put = [&](size_t i) {
                    DWORD v = 0xFF000000;
                    for (int c = 0; c < 3; c++) v |= (DWORD)std::clamp((int)(px[i] >> c * 8 & 255) + add[c], 0, 255) << c * 8;
                    px[i] = v;
                };
                for (int y = 0; y < h; y++) {
                    const size_t i = (size_t)y * w + x;
                    if (hidden[i]) {
                        if (known) put(i);
                        else wait++;
                        continue;
                    }
                    for (int c = 0; c < 3; c++) add[c] = (int)(seen[i] >> c * 8 & 255) - (int)(px[i] >> c * 8 & 255);
                    // A change that big is not glass: the page moved on meanwhile.
                    if (abs(add[0]) + abs(add[1]) + abs(add[2]) > 260) add[0] = add[1] = add[2] = 0;
                    if (!known) for (int k = 0; k < wait; k++) put((size_t)k * w + x);
                    known = true;
                    px[i] = seen[i] | 0xFF000000;
                }
                if (!known) for (int k = 0; k < wait; k++) put((size_t)k * w + x);
            }
        }
    }
    if (bmp) DeleteObject(bmp);
    if (dc) DeleteDC(dc);
    ReleaseDC(nullptr, screen);
    return ok;
}
