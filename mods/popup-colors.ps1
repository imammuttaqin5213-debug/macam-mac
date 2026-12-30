# The colours of our desktop widgets for the boxes that Windows itself shows: volume, brightness, tray, menus,
# notifications, quick settings and calendar. Read by the installers; each entry is a target and its styles.
# The words with a dollar sign are filled in by the styler mods: theme-colors.txt gives them the colours of the look chosen in
# System Settings > Appearance; the values in $lookDefault serve when that change is missing.
function Glass($round) { 'Background:=$MacGlass'; 'BorderBrush:=$MacEdge'; 'BorderThickness=1'; "CornerRadius=`$MacRound$round"; 'Shadow:='; 'RequestedTheme=$MacTheme' }
$clear = 'Background=Transparent'; $film = 'Background=$MacFilmRest'
$menu = @(, @('MenuFlyoutPresenter', (Glass Menu)))
$tip = @(, @('ToolTip > ContentPresenter#LayoutRoot', (Glass Tip)))
$slide = @(@('Rectangle#HorizontalTrackRect', 'Fill=$MacTrack'), @('Rectangle#HorizontalDecreaseRect', 'Fill=$MacFill'), @('Windows.UI.Xaml.Controls.Primitives.Thumb#HorizontalThumb > Border > Ellipse#SliderInnerThumb', 'Fill=$MacFill'))
$popupStyles = @{
    'windows-11-taskbar-styler' = $menu + $tip + @(
        @('Grid#ConfirmatorMainGrid', (Glass Big)),
        @('Grid#ConfirmatorMainGrid > * > Rectangle#HorizontalTrackRect', 'Fill=$MacTrack'),
        @('Grid#ConfirmatorMainGrid > * > Rectangle#HorizontalDecreaseRect', 'Fill=$MacFill'),
        @('Grid#ConfirmatorMainGrid > * > TextBlock', 'Foreground=$MacInk'),
        @('Border#OverflowFlyoutBackgroundBorder', (Glass Mid)),
        @('Taskbar.TaskbarBackground#HoverFlyoutBackgroundControl > Grid > Rectangle#BackgroundFill', 'Fill:=$MacGlass'),
        @('WindowsInternal.ComposableShell.Experiences.TextInput.Common.InputSwitcher > ContentControl > ContentPresenter > Grid', (Glass Mid)))
    'windows-11-notification-center-styler' = $menu + $tip + $slide + @(
        @('Grid#NotificationCenterGrid', (Glass Big)), @('Grid#CalendarCenterGrid', (Glass Big)), @('Grid#ControlCenterRegion', (Glass Big)), @('Grid#MediaTransportControlsRegion', (Glass Big)),
        @('Border#JumpListRestyledAcrylic', (Glass Mid)),
        # The words and signs of the Dock's right-click menu: their theme is not that of the box behind them.
        @('JumpViewUI.TaskbarJumpListFrame', 'RequestedTheme=$MacTheme'), @('JumpViewUI.JumpListControl#JumpList', 'RequestedTheme=$MacTheme'), @('Grid#JumpListGrid', 'RequestedTheme=$MacTheme'),
        @('TextBlock#DisplayNameTextBlock', 'Foreground=$MacInk'), @('TextBlock#HeadingTextBlock', 'Foreground=$MacInk'), @('JumpViewUI.SystemItemControl > Grid > Grid > TextBlock', 'Foreground=$MacInk'), @('Button#PinButton', 'Foreground=$MacInk'),
        @('Border#ToastBackgroundBorder, Border#ToastBackgroundBorder2', (Glass Mid)),
        @('Grid#MediaTransportControlsRoot', $clear), @('ActionCenter.FlexibleToastView#FlexibleNormalToastView', $clear, 'Shadow:=', 'RequestedTheme=$MacTheme'),
        @('Grid#L1Grid > Border', $clear), @('ContentPresenter#PageContent', $clear), @('ContentPresenter#PageContent > Grid > Border', $clear),
        @('QuickActions.ControlCenter.AccessibleWindow#PageWindow > ContentPresenter > Grid#FullScreenPageRoot', $clear),
        @('ScrollViewer#CalendarControlScrollViewer', $clear), @('Border#CalendarHeaderMinimizedOverlay', $clear), @('ActionCenter.FocusSessionControl#FocusSessionControl > Grid#FocusGrid', $film, 'CornerRadius=$MacRoundSmall'),
        @('Grid#NotificationCenterTopBanner', $film, 'CornerRadius=$MacRoundSmall'), @('Grid > Border#ItemOpaquePlating', $film, 'CornerRadius=$MacRoundSmall', 'BorderThickness=0'),
        @('ControlCenter.PaginatedToggleButton > ContentPresenter#ContentPresenter@CommonStates, QuickActions.AccessibleToggleButton > ContentPresenter#ContentPresenter@CommonStates',
            'Background@Normal=$MacFilmRest', 'Background@PointerOver=$MacFilmOver', 'Background@Pressed=$MacFilmDown', 'Background@Disabled=$MacFilmOff',
            'Background@Checked=$MacOnRest', 'Background@CheckedPointerOver=$MacOnOver', 'Background@CheckedPressed=$MacOnDown',
            'Foreground@Checked=$MacOnInk', 'Foreground@CheckedPointerOver=$MacOnInk', 'Foreground@CheckedPressed=$MacOnInk', 'BorderThickness=0', 'CornerRadius=$MacRoundSmall'))
}
$lookDefault = [ordered]@{
    MacGlass = '<WindhawkBlur BlurAmount="18" TintColor="#AF08080E" FallbackColor="#FF08080E"/>'
    MacEdge = '<LinearGradientBrush StartPoint="0,0" EndPoint="0,1"><GradientStop Color="#C8FFFFFF" Offset="0"/><GradientStop Color="#40FFFFFF" Offset="0.45"/><GradientStop Color="#80FFFFFF" Offset="1"/></LinearGradientBrush>'
    MacTheme = 'Dark'; MacInk = 'White'; MacTrack = '#40FFFFFF'; MacFill = 'White'; MacFilmRest = '#1EFFFFFF'; MacFilmOver = '#33FFFFFF'; MacFilmDown = '#44FFFFFF'; MacFilmOff = '#10FFFFFF'
    MacOnRest = 'White'; MacOnOver = '#E6FFFFFF'; MacOnDown = '#CCFFFFFF'; MacOnInk = '#FF1C1C1E'; MacRoundBig = 22; MacRoundMid = 18; MacRoundMenu = 12; MacRoundTip = 10; MacRoundSmall = 14
}
# Puts the text of theme-colors.txt into the source of a styler mod, so that it follows the chosen look by itself.
function Add-ThemeColors([string]$t, [string]$colors) {
    $t = $t -replace "`r`n", "`n"; $colors = $colors -replace "`r`n", "`n"
    foreach ($r in @("StyleConstants LoadStyleConstants(`n", ($colors + "StyleConstants LoadStyleConstants(`n")),
        @("    return result;`n}`n`nElementMatcher ElementMatcherFromString(", "    for (const auto& c : MacConstants()) {`n        if (auto parsed = ParseStyleConstant(c, result)) {`n            addToResult(std::move(*parsed));`n        }`n    }`n`n    return result;`n}`n`nElementMatcher ElementMatcherFromString("),
        @("void Wh_ModAfterInit() {`n    Wh_Log(L`">`");`n", "void Wh_ModAfterInit() {`n    Wh_Log(L`">`");`n    MacStart();`n"),
        @("void Wh_ModUninit() {`n    Wh_Log(L`">`");`n", "void Wh_ModUninit() {`n    Wh_Log(L`">`");`n    MacStop();`n"),
        @("void Wh_ModSettingsChanged() {`n    Wh_Log(L`">`");`n", "void MacReapply() {`n    Wh_Log(L`">`");`n    std::lock_guard<std::mutex> one(g_macBusy);`n")) {
        if (($t.Length - $t.Replace($r[0], '').Length) -ne $r[0].Length) { throw "The styler source has changed near: $($r[0])" }
        $t = $t.Replace($r[0], $r[1])
    }
    $t.TrimEnd() + "`n`nvoid Wh_ModSettingsChanged() {`n    MacReapply();`n}`n"
}
# The settings as Windhawk keeps them.
function Get-PopupSettings($id) {
    $o = [ordered]@{ theme = '' }; if ($id -like '*taskbar*') { $o['clickThroughTaskbar'] = 0; $o['xamlDiagnosticsHandling'] = 'alert' }; $i = 0
    foreach ($e in $popupStyles[$id]) { $o["controlStyles[$i].target"] = $e[0]; $j = 0; foreach ($x in $e[1..99] | ForEach-Object { $_ }) { $o["controlStyles[$i].styles[$j]"] = $x; $j++ }; $i++ }
    $j = 0; foreach ($n in $lookDefault.Keys) { $o["styleConstants[$j]"] = "$n=$($lookDefault[$n])"; $j++ }; $o["styleConstants[$j]"] = ''; $o['themeResourceVariables[0]'] = ''; $o
}
