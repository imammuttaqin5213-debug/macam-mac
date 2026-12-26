"""Makes our own copy of two Windhawk catalog mods from their newest official source.

    python tambalan.py <mod id> <official source> <output>

The copy gets its own id (local@<id>-macam), so updating the catalog mod never
replaces it, and carries the changes below. A change whose spot is gone from a
new version stops the script with a message instead of building half of it.
"""
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).parent


def edit(s, old, new, what):
    if s.count(old) != 1:
        sys.exit(f"tambalan: the spot for '{what}' is not in this version ({s.count(old)} found)")
    return s.replace(old, new)


def genie(s):
    lights = (HERE / "genie-lights.inc").read_text(encoding="utf-8")
    s = edit(s, "    if (!(style & WS_CAPTION)) return false;",
             "    // The macOS Tahoe app windows draw their own title bar (WindowStyle.None),\n"
             "    // so they carry the marker instead of WS_CAPTION.\n"
             "    if (!(style & WS_CAPTION) && !GetPropW(hWnd, L\"MacamMacApp\")) return false;",
             "Mac apps get the genie")
    m = re.search(r"\n[^\n]*\bMacGenieIsLaunchWindow\(HWND hWnd[^\n]*\{\n", s)
    if not m:
        sys.exit("tambalan: MacGenieIsLaunchWindow is not in this version")
    s = s[:m.start() + 1] + lights + "\n" + s[m.start() + 1:]
    s = edit(s, "    int w = rect.right - rect.left;\n",
             "    // Local change: the Mac apps draw their own shadow in a see-through margin\n"
             "    // around the page; the genie takes only the page, without that margin.\n"
             "    if (HANDLE inset = GetPropW(hWnd, L\"MacamMacInset\")) {\n"
             "        const int n = (int)(INT_PTR)inset;\n"
             "        if (rect.right - rect.left > 4 * n && rect.bottom - rect.top > 4 * n) InflateRect(&rect, -n, -n);\n"
             "    }\n"
             "    int w = rect.right - rect.left;\n", "the page without its shadow margin")
    s = edit(s, "        BOOL screenGrab = isClosing && GetForegroundWindow() == hWnd &&",
             "        BOOL screenGrab = isClosing && GetForegroundWindow() == hWnd && !GetPropW(hWnd, L\"MacamMacInset\") &&",
             "no screen grab of a Mac app's margin")
    s = edit(s, "    // Rising genie; reveals the real window at teardown the same way it was hidden.\n",
             "    // Local change: a Mac app says when its page is all there.\n"
             "    for (int i = 0; i < 40 && GetPropW(hWnd, L\"MacamMacApp\") && !GetPropW(hWnd, L\"MacamMacReady\") &&\n"
             "                    !g_unloading.load(std::memory_order_relaxed); ++i) {\n        Sleep(25);\n    }\n"
             "    if (GetPropW(hWnd, L\"MacamMacReady\")) Sleep(20);\n\n"
             "    // Rising genie; reveals the real window at teardown the same way it was hidden.\n", "wait for a Mac app's page")
    # Dialog-like windows (System Information, Character Map) and old apps have default
    # procedures of their own, which the catalog mod doesn't see.
    more = "".join(
        f"static LRESULT(WINAPI* {n}_Original)(HWND, UINT, WPARAM, LPARAM);\n"
        f"LRESULT WINAPI {n}_Hook(HWND hWnd, UINT Msg, WPARAM wParam, LPARAM lParam) {{\n"
        "    const UINT cmd = Msg == WM_SYSCOMMAND ? wParam & 0xFFF0 : 0;\n"
        "    if (cmd == SC_MINIMIZE || cmd == SC_MAXIMIZE || cmd == SC_RESTORE)\n"
        "        return DefWindowProcW_Hook(hWnd, Msg, wParam, lParam);\n"
        f"    return {n}_Original(hWnd, Msg, wParam, lParam);\n}}\n\n" for n in ("DefDlgProcW", "DefDlgProcA", "DefWindowProcA"))
    s = edit(s, "BOOL Wh_ModInit() {\n", "// Local change: the same for dialogs and old apps.\n" + more + "BOOL Wh_ModInit() {\n", "more default procedures")
    s = edit(s, "    Wh_SetFunctionHook((void*)DestroyWindow,",
             "".join(f"    Wh_SetFunctionHook((void*){n}, (void*){n}_Hook, (void**)&{n}_Original);\n" for n in ("DefDlgProcW", "DefDlgProcA", "DefWindowProcA"))
             + "    Wh_SetFunctionHook((void*)DestroyWindow,", "hooks for them")
    # Chrome hides its window and only destroys it later: that is its close.
    s = edit(s, "        !g_hideAsClose.load(std::memory_order_relaxed)) {\n        return false;\n    }\n    if (!IsWindow(hWnd) || !IsWindowVisible(hWnd)",
             "        (!g_hideAsClose.load(std::memory_order_relaxed) &&\n"
             "         (!MacPaintsItself(hWnd) || (GetAsyncKeyState(VK_LBUTTON) & 0x8000)))) {   // A tab being dragged.\n"
             "        return false;\n    }\n    if (!IsWindow(hWnd) || !IsWindowVisible(hWnd)", "Chrome's close")
    s = edit(s, "    MacGenieWaitCloseAnim(hWnd, 3500);\n    return true;\n",
             "    // Its other windows go on meanwhile.\n"
             "    if (!MacPaintsItself(hWnd) || !MacGenieHasOtherAppWindow(hWnd)) MacGenieWaitCloseAnim(hWnd, 3500);\n    return true;\n", "no waiting for the last window")
    zoom = (HERE / "genie-zoom.inc").read_text(encoding="utf-8")
    s = edit(s, "BOOL WINAPI ShowWindow_Hook(HWND hWnd, int nCmdShow) {\n",
             zoom + "BOOL WINAPI ShowWindow_Hook(HWND hWnd, int nCmdShow) {\n", "zoom code")
    s = edit(s, "        return ShowWindow_Original(hWnd, nCmdShow);\n    }\n\n    LONG_PTR launchOrigEx;\n",
             "        return ShowWindow_Original(hWnd, nCmdShow);\n    }\n\n"
             "    if (MacZoomCmd(hWnd, nCmdShow == SW_SHOWMAXIMIZED, nCmdShow == SW_RESTORE || nCmdShow == SW_SHOWNORMAL)) {\n"
             "        return MacZoom(hWnd, [&] { return ShowWindow_Original(hWnd, nCmdShow); });\n    }\n\n"
             "    LONG_PTR launchOrigEx;\n", "zoom on ShowWindow")
    s = edit(s, "    if (Msg == WM_SHOWWINDOW && wParam && !IsIconic(hWnd)) {\n",
             "    if (Msg == WM_SYSCOMMAND &&\n"
             "        MacZoomCmd(hWnd, (wParam & 0xFFF0) == SC_MAXIMIZE, (wParam & 0xFFF0) == SC_RESTORE)) {\n"
             "        return MacZoom(hWnd, [&] { return DefWindowProcW_Original(hWnd, Msg, wParam, lParam); });\n    }\n"
             "    if (Msg == WM_SHOWWINDOW && wParam && !IsIconic(hWnd)) {\n", "zoom on the green button")
    s = edit(s, "#include <algorithm>\n", "#include <algorithm>\n#include <memory>\n", "memory")
    smooth = (HERE / "genie-smooth.inc").read_text(encoding="utf-8")
    spot = re.search(r"\n(?:(?://[^\n]*)?\n)*DWORD WINAPI MacGenieAnimThread\(LPVOID", s)
    if not spot:
        sys.exit("tambalan: MacGenieAnimThread is not in this version")
    s = s[:spot.start() + 1] + "static bool MacGenieIsCloaked(HWND hWnd);\n\n" + smooth + s[spot.start():]
    head, rest = s.split("DWORD WINAPI MacGenieAnimThread(LPVOID", 1)
    body, tail = rest.split("DWORD WINAPI MacGenieAnimThreadClassic(LPVOID", 1)
    body = edit(body, "    if (g_d2dFactory && gdiOk) {\n",
                "    // Local change: drawn row by row, at the full rate of the screen.\n"
                "    const bool smooth = gdiOk && MacSmoothGenie(data, wGeom, iGeom, {vLeft, vTop}, {vWidth, vHeight},\n"
                "                                                hGhost, hScreenDC, hMemDC, (DWORD*)pTargetBits);\n"
                "    if (!smooth && g_d2dFactory && gdiOk) {\n", "the smooth genie")
    body = edit(body, "    DeleteObject(data->hBitmap);   // frees data->pBits (DIB section)\n",
                "    std::vector<DWORD> seen;   // What the picture showed, until the real window shows it too.\n"
                "    if (smooth && data->isRising && MacPaintsItself(data->hRealWnd)) {\n"
                "        seen.assign((DWORD*)data->pBits, (DWORD*)data->pBits + (size_t)data->width * data->height);\n    }\n"
                "    DeleteObject(data->hBitmap);   // frees data->pBits (DIB section)\n", "keep the picture")
    body = edit(body, "    if (!d2dOk) MacGenieSkipRender(data);\n", "    if (!smooth && !d2dOk) MacGenieSkipRender(data);\n", "no skip after the smooth genie")
    body = edit(body, "    if (hGhost) DestroyWindow(hGhost);\n",
                "    if (smooth && data->isRising) {\n"
                "        if (seen.size()) MacPainted(data->hRealWnd, data->targetRect, seen.data());\n"
                "        MacFadeOut(hGhost);\n    }\n    if (hGhost) DestroyWindow(hGhost);\n", "soft end")
    s = head + "DWORD WINAPI MacGenieAnimThread(LPVOID" + body + "DWORD WINAPI MacGenieAnimThreadClassic(LPVOID" + tail
    s = edit(s, "        if (!CaptureNow()) {\n",
             "        // Local change: the colors of the screen, so nothing changes color when it starts.\n"
             "        if (MacSeen(hWnd, rect, (DWORD*)data->pBits, w, h, CaptureNow)) {\n"
             "            MacGenieRoundCorners(hWnd, (DWORD*)data->pBits, w, h);\n"
             "        } else if (!CaptureNow()) {\n", "the colors of the screen")
    return edit(s, "        CopySnapshot(pTempBits);\n",
                "        CopySnapshot(pTempBits);\n        if (!screenGrab) {\n            // A window that never painted yet shows its empty page.\n"
                "            if (rising || !MacPaintsItself(hWnd)) MacGenieFillGlass(hWnd, (DWORD*)data->pBits, (size_t)w * h);\n"
                "            MacGlassOver(hWnd, rect, (DWORD*)data->pBits, w, h);\n        }\n"
                "        MacGenieRoundCorners(hWnd, (DWORD*)data->pBits, w, h);\n        MacGenieDrawLights(hWnd, rect, data->pBits, w, h);\n",
                "the buttons in the window's picture")


def translucent(s):
    s = edit(s, "VOID EnableBlurBehind(HWND hWnd)\n{",
             "static bool SystemIsLight()\n{\n    DWORD v = 0, n = sizeof(v);\n"
             "    return RegGetValueW(HKEY_CURRENT_USER, L\"Software\\\\Microsoft\\\\Windows\\\\CurrentVersion\\\\Themes\\\\Personalize\",\n"
             "                        L\"AppsUseLightTheme\", RRF_RT_REG_DWORD, nullptr, &v, &n) == ERROR_SUCCESS && v;\n}\n\n"
             "VOID EnableBlurBehind(HWND hWnd)\n{", "light check")
    s = edit(s, "        accentPolicy.GradientColor = g_settings.AccentBlurBehindClr;",
             "        // Local change: the configured blend is dark; Light mode gets a pale one,\n"
             "        // where the windows' dark text stays readable.\n"
             "        accentPolicy.GradientColor = SystemIsLight() ? 0xD0F8F5F5 : g_settings.AccentBlurBehindClr;\n"
             "        SetPropW(hWnd, L\"TranslucentWindowsBlur\", (HANDLE)1);", "pale blend in Light mode")
    return edit(s, "            ReleaseSRWLockExclusive(&g_ThemeChangeLock);\n        }\n    }",
                "            ReleaseSRWLockExclusive(&g_ThemeChangeLock);\n\n"
                "            if (GetPropW(hWnd, L\"TranslucentWindowsBlur\"))\n                EnableBlurBehind(hWnd);\n        }\n    }",
                "blend again when the theme changes")


def main():
    mod, src, out = sys.argv[1:4]
    s = pathlib.Path(src).read_text(encoding="utf-8").replace("\r\n", "\n")
    s = {"macos-minimize-animation": genie, "translucent-windows": translucent}[mod](s)
    s = edit(s, f"// @id              {mod}\n", f"// @id              {mod}-macam\n", "id")
    s = re.sub(r"(// @name +)([^\n]+)", r"\1\2 (Macam Mac)", s, count=1)
    pathlib.Path(out).write_text(s, encoding="utf-8", newline="\n")
    print(f"{mod}: {re.search(r'@version +(\S+)', s).group(1)}")


main()
