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
    return edit(s, "        CopySnapshot(pTempBits);\n",
                "        CopySnapshot(pTempBits);\n        if (!screenGrab) MacGenieFillGlass(hWnd, (DWORD*)data->pBits, (size_t)w * h);\n"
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
