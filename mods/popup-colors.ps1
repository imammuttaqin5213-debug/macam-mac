# The colours of our desktop widgets for the boxes that Windows itself shows: volume, brightness, tray, menus,
# notifications, quick settings and calendar. Read by the installers; each entry is a target and its styles.
$glass = '<WindhawkBlur BlurAmount="18" TintColor="#AF08080E" FallbackColor="#FF08080E"/>'
$edge = '<LinearGradientBrush StartPoint="0,0" EndPoint="0,1"><GradientStop Color="#C8FFFFFF" Offset="0"/><GradientStop Color="#40FFFFFF" Offset="0.45"/><GradientStop Color="#80FFFFFF" Offset="1"/></LinearGradientBrush>'
function Glass($round) { "Background:=$glass"; "BorderBrush:=$edge"; 'BorderThickness=1'; "CornerRadius=$round"; 'Shadow:=' }
$clear = 'Background=Transparent'; $film = 'Background=#1EFFFFFF'
$menu = @(, @('MenuFlyoutPresenter', (Glass 14)))
$tip = @(, @('ToolTip > ContentPresenter#LayoutRoot', (Glass 10)))
$slide = @(@('Rectangle#HorizontalTrackRect', 'Fill=#40FFFFFF'), @('Rectangle#HorizontalDecreaseRect', 'Fill=White'), @('Windows.UI.Xaml.Controls.Primitives.Thumb#HorizontalThumb > Border > Ellipse#SliderInnerThumb', 'Fill=White'))
$popupStyles = @{
    'windows-11-taskbar-styler' = $menu + $tip + @(
        @('Grid#ConfirmatorMainGrid', (Glass 22)),
        @('Grid#ConfirmatorMainGrid > * > Rectangle#HorizontalTrackRect', 'Fill=#40FFFFFF'),
        @('Grid#ConfirmatorMainGrid > * > Rectangle#HorizontalDecreaseRect', 'Fill=White'),
        @('Grid#ConfirmatorMainGrid > * > TextBlock', 'Foreground=White'),
        @('Border#OverflowFlyoutBackgroundBorder', (Glass 18)),
        @('Taskbar.TaskbarBackground#HoverFlyoutBackgroundControl > Grid > Rectangle#BackgroundFill', "Fill:=$glass"),
        @('WindowsInternal.ComposableShell.Experiences.TextInput.Common.InputSwitcher > ContentControl > ContentPresenter > Grid', (Glass 18)))
    'windows-11-notification-center-styler' = $menu + $tip + $slide + @(
        @('Grid#NotificationCenterGrid', (Glass 22)), @('Grid#CalendarCenterGrid', (Glass 22)), @('Grid#ControlCenterRegion', (Glass 22)), @('Grid#MediaTransportControlsRegion', (Glass 22)),
        @('Border#JumpListRestyledAcrylic', (Glass 18)), @('Border#ToastBackgroundBorder, Border#ToastBackgroundBorder2', (Glass 18)),
        @('Grid#MediaTransportControlsRoot', $clear), @('ActionCenter.FlexibleToastView#FlexibleNormalToastView', $clear, 'Shadow:='),
        @('Grid#L1Grid > Border', $clear), @('ContentPresenter#PageContent', $clear), @('ContentPresenter#PageContent > Grid > Border', $clear),
        @('QuickActions.ControlCenter.AccessibleWindow#PageWindow > ContentPresenter > Grid#FullScreenPageRoot', $clear),
        @('ScrollViewer#CalendarControlScrollViewer', $clear), @('Border#CalendarHeaderMinimizedOverlay', $clear), @('ActionCenter.FocusSessionControl#FocusSessionControl > Grid#FocusGrid', $film, 'CornerRadius=14'),
        @('Grid#NotificationCenterTopBanner', $film, 'CornerRadius=14'), @('Grid > Border#ItemOpaquePlating', $film, 'CornerRadius=14', 'BorderThickness=0'),
        @('ControlCenter.PaginatedToggleButton > ContentPresenter#ContentPresenter@CommonStates, QuickActions.AccessibleToggleButton > ContentPresenter#ContentPresenter@CommonStates',
            'Background@Normal=#1EFFFFFF', 'Background@PointerOver=#33FFFFFF', 'Background@Pressed=#44FFFFFF', 'Background@Disabled=#10FFFFFF',
            'Background@Checked=White', 'Background@CheckedPointerOver=#E6FFFFFF', 'Background@CheckedPressed=#CCFFFFFF',
            'Foreground@Checked=#FF1C1C1E', 'Foreground@CheckedPointerOver=#FF1C1C1E', 'Foreground@CheckedPressed=#FF1C1C1E', 'BorderThickness=0', 'CornerRadius=14'))
}
# The settings as Windhawk keeps them.
function Get-PopupSettings($id) {
    $o = [ordered]@{ theme = '' }; if ($id -like '*taskbar*') { $o['clickThroughTaskbar'] = 0; $o['xamlDiagnosticsHandling'] = 'alert' }; $i = 0
    foreach ($e in $popupStyles[$id]) { $o["controlStyles[$i].target"] = $e[0]; $j = 0; foreach ($x in $e[1..99] | ForEach-Object { $_ }) { $o["controlStyles[$i].styles[$j]"] = $x; $j++ }; $i++ }
    $o['styleConstants[0]'] = ''; $o['themeResourceVariables[0]'] = ''; $o
}
