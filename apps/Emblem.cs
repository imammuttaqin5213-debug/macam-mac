// The signs in the coloured tiles of System Settings, drawn after macOS 26 and 27 on a square of 100 points.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Emblem
{
    // Signs that Windows' icon font has no number for.
    public const int Looks = 1, LockDots = 2, DiskFull = 3, KeyDots = 4, Place = 5, IslandBar = 6, Saver = 7, Arrow = 8, Voice = 9, Contacts = 10, Calendar = 11, Photos = 12, FindMy = 13;

    // Parts of a sign: F fills, S<width> draws a line, B<width> does both; then a colour (none = white, @ = the tile's own, two = top>bottom) and a shape:
    // a path, "R x y w h r" for a box, "O x y r" for a circle, "A x y r gap" for a ring that is open at the bottom, "T" for a gear.
    static readonly Dictionary<int, string> All = new Dictionary<int, string> {
        { 0xE701, "S8.5:M19,42A44,44,0,0,1,81,42|S8.5:M31,54.5A27,27,0,0,1,69,54.5|B4:M42.5,66A11,11,0,0,1,57.5,66L50,72.5Z" },
        { 0xE702, "S5:M31,34L68,65L49,82V18L68,35L31,66" },
        { 0xE774, "S4.4:O 50 50 32.5|S3.8:M55,18C39,29,33,50,39,80|S3.8:M55,18C59,38,57,62,49,82|S3.8:M55,18C70,30,75,50,69,75|S3.8:M22,33C38,43,62,42,78,33|S3.8:M18,55C36,64,64,62,82,48|S3.8:M28,73C44,76,62,73,77,65" },
        { 0xE705, "S3.8:O 50 37 24|S3:M54,13.5C42,21,37,37,42,59|S3:M54,13.5C57,28,55,46,50,60.5|S3:M54,13.5C65,23,68,38,64,56|S3:M29.5,25C41,32,59,31,70.5,25|S3:M26.5,41C40,47,60,46,73.5,37|S3.8:M50,61V80M21,80.5H79|F@:O 50 80.5 9|F:O 50 80.5 6.5" },
        { 0xE83F, "S3.8:R 16.5 34.5 65 31 9.5|F:R 21.5 39.5 55 21 5.5|F:M86,43.5C91.5,45.5,91.5,54.5,86,56.5Z" },
        { 0xE713, "F:T 50 50 1" },
        { 0xE895, "F:T 48 52 .92|F@:O 72.5 27.5 15|F:O 72.5 27.5 11" },
        { 0xE776, "S4.2:O 50 50 33|F:O 50 31.5 4.8|S4.4:M34.5,40.5L46,43.3H54L65.5,40.5|F:R 44 41.5 12 17 2|S4.4:M46.2,45V56.5L42,71M53.8,45V56.5L58,71" },
        { Looks, "F:M50,15A35,35,0,0,0,50,85V64.5A14.5,14.5,0,0,1,50,35.5Z|S5.2:M50,17.6A32.4,32.4,0,0,1,50,82.4|F:M50,35.5A14.5,14.5,0,0,1,50,64.5Z" },
        { 0xE90E, "S4.6:R 19 26.5 62 47 9.5|S3.6:M20,36.5H80|F:R 28.5 59.5 43 8 2.5" },
        { 0xE706, "F:O 50 50 16|S4.8:M50,24.5V18.5M50,75.5V81.5M24.5,50H18.5M75.5,50H81.5M32,32L27.8,27.8M68,32L72.2,27.8M32,68L27.8,72.2M68,68L72.2,72.2" },
        { 0xE9E9, "S4.2:R 21.5 20.5 58 25 12.5|F:R 26.5 25.5 25 15 7.5|F:R 19.4 53.5 62.2 29 14.5|F@:R 49.5 58.3 26.5 19.4 9.7" },
        { 0xE721, "S4.6:O 44.5 42.5 23.5|S8:M63.5,62.5L77.5,77" },
        { 0xEA8F, "F:M50,19.5C38,19.5,32.5,29,32,42C31.5,54,27,58,22,65C20,68,21.5,70.5,25,70.5H75C78.5,70.5,80,68,78,65C73,58,68.5,54,68,42C67.5,29,62,19.5,50,19.5Z|F:M40.5,75.5H59.5C58.5,81,54.5,83.5,50,83.5C45.5,83.5,41.5,81,40.5,75.5Z|F@:O 65.5 27.5 15|F:O 65.5 27.5 11" },
        { 0xE767, "B2:M17.5,43.5A2.5,2.5,0,0,1,20,41H30L45,27.5V72.5L30,59H20A2.5,2.5,0,0,1,17.5,56.5Z|S4.4:M57.5,41C61.5,46,61.5,54,57.5,59|S4.4:M67,34.5C74.5,43.5,74.5,56.5,67,65.5|S4.4:M77,27.5C88,40.5,88,59.5,77,72.5" },
        { 0xE708, "B1.5:M42.5,22.5A30.5,30.5,0,1,0,79.5,60.5A29.5,29.5,0,0,1,42.5,22.5Z" },
        { 0xE916, "B3:M33,19.5H67M33,80.5H67|S4:M33,20V28C33,38.5,46.5,43.5,46.5,50C46.5,56.5,33,61.5,33,72V80M67,20V28C67,38.5,53.5,43.5,53.5,50C53.5,56.5,67,61.5,67,72V80|F:M33,19H67V29L63.5,34H36.5L33,29Z|F:M50,61.5L64.5,77H35.5Z" },
        { LockDots, "F:R 33.5 37.5 33 25.5 4|S5:M40.5,40V29A9.5,9.5,0,0,1,59.5,29V40|F:O 25.5 77 5.4|F:O 41.8 77 5.4|F:O 58.2 77 5.4|F:O 74.5 77 5.4" },
        { 0xE72E, "F:R 28.5 45 43 33.5 5.5|S6:M37,47V33.5A13,13,0,0,1,63,33.5V47" },
        { 0xE8D7, "S7.4:M34,58V29.5M42.4,52V21.5M50.8,52V19M59.2,52V24|F:M30.3,45H62.9V58L69.6,45.5C71.8,41.6,77.6,43.6,76.3,48.2C73,60,69,73.5,62,79C54,85,40.5,84.5,35,77C31,71.5,30.3,64,30.3,57Z" },
        { 0xE928, "S3.8#FC4668>#F0285A:M19,57C15,35,29,17.5,50,17.5C65,17.5,76,26,80.5,38M82.5,47C83,52,82.5,57,81.5,61|S3.8#FC4668>#F0285A:M22.5,68C18.5,43,28,25.5,49,25.5C68,25.5,76,41,75,58C74.8,63,74,67,73,71|S3.8#FC4668>#F0285A:M29.5,76C25.5,52,30,33.5,49.5,33.5C66,33.5,68.5,49,67,64C66.5,69,65.5,73,64.5,77|S3.8#FC4668>#F0285A:M37,80.5C32.5,58,34.5,41.5,49.5,41.5C60.5,41.5,61,53,59.5,65C59,71,57.5,77,56,81.5|S3.8#FC4668>#F0285A:M45,82.5C41,66,41,49.5,49,49.5C54.5,49.5,53.5,61,52,69.5C51.3,74,50.3,78.5,49,82.5" },
        { 0xE716, "F:O 32.5 39 9.8|F:M14.5,76C12.5,76,11.5,75,11.5,73C12,62,21,54,32.5,54C37,54,40,55,43,57C38.5,62,36.5,68,37,76Z|F:O 64.5 36.5 11.6|F:M44,76C42,76,41,75,41.2,72.5C42.5,61,52,53.5,65,53.5C78,53.5,87.5,61,88.8,72.5C89,75,88,76,86,76Z" },
        { 0xE77B, "F:O 50 35 14.5|F:M27.5,79C25.5,79,24.5,78,24.6,75.8C25.6,63,35,55,50,55C65,55,74.4,63,75.4,75.8C75.5,78,74.5,79,72.5,79Z" },
        { 0xE7FC, "F#FFE100>#FFA400:O 64.5 32 18.5|F#F2FF1493>#F2FF1E32:O 44.5 42.5 28.8|F#C09B4DFF>#C0A24BE8:O 40.5 74 13.8|F#F03CA0FF>#F00A7CFF:O 69 65 19.2" },
        { 0xE753, "F#6CC5FA>#3A9FF8:M27.5,76A16,16,0,0,1,24.5,44.5C25.5,36,34,31.5,41,34.5C45.5,23.5,59,20.5,67,26.5C74,32,76,39.5,74.5,45.5C83.5,45.5,89,52.5,89,60.5C89,69.5,82,76,73,76Z" },
        { '@', "" },
        { 0xE765, "F:R 14 29 72 43.5 6.5|S4.4@:M23.2,39H27.2M33.2,39H37.2M43.2,39H47.2M53.2,39H57.2M63.2,39H67.2M73.2,39H77.2M23.2,50H27.2M33.2,50H37.2M43.2,50H47.2M53.2,50H57.2M63.2,50H67.2M73.2,50H77.2M23.2,61.5H27.2M35,61.5H65.4M73.2,61.5H77.2" },
        { 0xE962, "F:R 36.5 17 27 66 13.5|F@:O 50 69 4" },
        { 0xEFA5, "F:R 17 16.5 56 47 6.5|S7@:M44,31C42,24.5,50.5,22,52.8,28L58,42.5C61,40,65,41,66.4,44C69.5,41.5,73.5,43,74.5,46C78,44.5,82,46.5,83,50L87,62C90,73,84.5,81.5,74.5,84.5C64.5,87.5,57,83,50,75.5L37.5,65C33.5,60.5,38,54.5,43.5,57.5L52,62Z|F:M44,31C42,24.5,50.5,22,52.8,28L58,42.5C61,40,65,41,66.4,44C69.5,41.5,73.5,43,74.5,46C78,44.5,82,46.5,83,50L87,62C90,73,84.5,81.5,74.5,84.5C64.5,87.5,57,83,50,75.5L37.5,65C33.5,60.5,38,54.5,43.5,57.5L52,62Z" },
        { 0xE749, "F:M35,19H65C69,19,71.5,21.5,71.5,26H28.5C28.5,21.5,31,19,35,19Z|F:R 17 30 66 39 9.5|F@:O 68.5 40.5 3.8|F@:R 26.5 48 47 37 6|F:R 31 52 38 30 4|S3.6@:M40,61.5H60M40,71.5H60" },
        { 0xE7F8, "S3.8:R 21.5 27.5 57 39 4|F#55FFFFFF:R 25 31 50 33 1|F:R 10.5 64 79 6.6 3.3" },
        { 0xEDA2, "F:M35,26H65C68.5,26,70.5,27.5,71.8,30.5L78.5,46.5C75.5,45.8,74,45.7,71,45.7H29C26,45.7,24.5,45.8,21.5,46.5L28.2,30.5C29.5,27.5,31.5,26,35,26Z|F:R 17 50.5 66 23 10.5|F@:O 71.5 62 3.8" },
        { DiskFull, "F:M35,26H65C68.5,26,70.5,27.5,71.8,30.5L78.5,46.5C75.5,45.8,74,45.7,71,45.7H29C26,45.7,24.5,45.8,21.5,46.5L28.2,30.5C29.5,27.5,31.5,26,35,26Z|F:R 17 50.5 66 23 10.5|S2.8@:M44,58V66.5M51,58V66.5M58,58V66.5M65,58V66.5M72,58V66.5" },
        { 0xE93E, "F#2F95F5>#0A7CF5:O 50 51 4.8|S4.4#2F95F5>#0A7CF5:A 50 51 13 38|S4.4#2F95F5>#0A7CF5:A 50 51 22 38|S4.4#2F95F5>#0A7CF5:A 50 51 31 38" },
        { KeyDots, "F:O 50 27 14|F@:O 50 22 3.6|F:M45,36H56V49L58,53L54,57L58,61.5L50,69L45,64Z|F:O 25.5 78 5|F:O 41.8 78 5|F:O 58.2 78 5|F:O 74.5 78 5" },
        { 0xEC92, "S4.2:R 18.5 22.5 54 49 8|F:M16.5,37V30A9.5,9.5,0,0,1,26,20.5H65A9.5,9.5,0,0,1,74.5,30V37Z|S4:M41,45.5H41.1M50.5,45.5H50.6M60,45.5H60.1M31.5,54.5H31.6M41,54.5H41.1M50.5,54.5H50.6M31.5,63H31.6M41,63H41.1|F@:O 72 65.5 17.5|F:O 72 65.5 14|S3.2@:M72,56.5V66.5H65" },
        { 0xF2B7, "S3.8:O 50 50 29|S3.4:M50,21V79M21,50H79|S3.4:M50,21C32,35,32,65,50,79C68,65,68,35,50,21|S3.4:M27,33.5C40,41,60,41,73,33.5M27,66.5C40,59,60,59,73,66.5" },
        { 0xEA37, "F:O 23 31 4|F:O 23 50 4|F:O 23 69 4|S4.8:M36,31H79M36,50H79M36,69H79" },
        { 0xE71D, "F:R 20 20 26 26 7|F:R 54 20 26 26 7|F:R 20 54 26 26 7|S4.2:R 56 56 22 22 6" },
        { 0xE72D, "B3:M50,16L84,50L50,84L16,50Z|F@:O 52 33 4.6|S5@:M50,42L46,54L55,60L57,70M46,54L38,66M41,47L50,42L60,50" },
        { 0xE81C, "S5:M27,34A28,28,0,1,1,22.5,54|F:M18,27L21,46L37,37Z|S5:M50,34V51L61,58" },
        { 0xE72C, "S6:M29,33A27,27,0,1,1,23.5,54|F:M17,28L21.5,47L38,36.5Z" },
        { Place, "B3:M78,22L52.5,80V49H21Z" },
        { 0xE81D, "B3:M78,22L52.5,80V49H21Z" },
        { 0xE8B7, "F:M19,37V30.5A6.5,6.5,0,0,1,25.5,24H39L45,30.5H74.5A6.5,6.5,0,0,1,81,37Z|F:M19,41H81V69.5A7,7,0,0,1,74,76.5H26A7,7,0,0,1,19,69.5Z" },
        { 0xEA18, "B3:M50,18C58,24,67,27,75,27V48C75,65,65,76,50,82.5C35,76,25,65,25,48V27C33,27,42,24,50,18Z" },
        { 0xE12B, "S3.8:O 50 50 29|S3.4:M50,21V79M21,50H79|S3.4:M50,21C32,35,32,65,50,79C68,65,68,35,50,21" },
        { 0xE839, "S5.5:M33,33L17,50L33,67M67,33L83,50L67,67|F:O 38 50 4.2|F:O 50 50 4.2|F:O 62 50 4.2" },
        { 0xE9D9, "F:R 21 53 14 25 3.5|F:R 43 38 14 40 3.5|F:R 65 22 14 56 3.5" },
        { 0xE789, "B4:M22,43H36L64,28V72L36,57H22Z|S5:M35,60L40,77M74,41C79,46,79,54,74,59" },
        { 0xE7F4, "S4.2:R 17 23 66 44 6|F#66FFFFFF:R 20 26 60 38 3|F:R 43 67 14 9 0|F:R 34 74 32 4.6 2.3" },
        { IslandBar, "S4.4:R 17 25 66 50 9|F:R 34 31.5 32 10.5 5.2" },
        { 0xF246, "F:R 19 20 28.5 28.5 8|F:R 52.5 20 28.5 28.5 8|F:R 19 53.5 62 26.5 8" },
        { Saver, "S4.2:R 17 23 66 44 6|F:R 34 74 32 4.6 2.3|F:R 43 67 14 9 0|F:M46,32A14,14,0,1,0,63,50A13.5,13.5,0,0,1,46,32Z" },
        { 0xE720, "F:R 39.5 17.5 21 38 10.5|S4.8:M29,46V48.5A21,21,0,0,0,71,48.5V46M50,70V81M39,81.5H61" },
        { Arrow, "B2:M38,20V71L48.5,60.5L56.5,79L64.5,75.5L56.5,57.5H71Z" },
        { 0xE8D4, "S4:O 57 45 28|F:O 57 30 4.2|S4:M44,37.5L53.5,40H60.5L70,37.5M54,41V52L50.5,64M60,41V52L63.5,64|F@:O 27 67 18.5|F:O 27 67 15|F@:M18,63.5H22L28,58.5V75.5L22,70.5H18Z|S2.6@:M32.5,62C35.5,65,35.5,69,32.5,72" },
        { 0xE8A3, "S4.6:O 44.5 42.5 23.5|S8:M63.5,62.5L77.5,77|S3.6:M39.5,33.5L44.5,29.5L49.5,33.5M39.5,51.5L44.5,55.5L49.5,51.5M35.5,37.5L31.5,42.5L35.5,47.5M53.5,37.5L57.5,42.5L53.5,47.5" },
        { 0xE7F0, "F:M26,23H74A9,9,0,0,1,83,32V58A9,9,0,0,1,74,67H50L36,79V67H26A9,9,0,0,1,17,58V32A9,9,0,0,1,26,23Z|S4.4@:M28,43H41M50,43H72M28,54.5H56M65,54.5H72" },
        { Voice, "S4.4:M50,26V74M40,36V64M60,36V64|B2:M17,50L28,43.5V56.5ZM83,50L72,43.5V56.5Z" },
        { 0xE722, "F:M24,33H33L38,25.5C39,24,40,23.5,42,23.5H58C60,23.5,61,24,62,25.5L67,33H76A8,8,0,0,1,84,41V67A8,8,0,0,1,76,75H24A8,8,0,0,1,16,67V41A8,8,0,0,1,24,33Z|S4.4@:O 50 53.5 13.5|F@:O 74.5 42.5 3" },
        { 0xE794, "S4.2:O 39 50 22|S4.2:O 61 50 22|F#77FFFFFF:M50,31.2A22,22,0,0,1,50,68.8A22,22,0,0,1,50,31.2Z" },
    };
    // Pictures of our own apps, for the rows that macOS shows with the app's logo.
    static readonly Dictionary<int, string> Apps = new Dictionary<int, string> { { Contacts, "contacts" }, { Calendar, "calendar" }, { Photos, "photos" }, { FindMy, "findmy" } };
    static readonly HashSet<int> Pale = new HashSet<int> { 0xE928, 0xE7FC, 0xE753, 0xE93E };
    static readonly Dictionary<long, ImageSource> made = new Dictionary<long, ImageSource>();

    // The colours of the tiles, top and bottom, as measured in macOS 27 and in macOS 26.
    static uint[] Tile(int g, uint c)
    {
        bool gate = U.Look == 0; if (g == 0xE721 && c == U.Gray && !gate) c = U.Blue; if (Pale.Contains(g)) return gate ? new uint[] { 0xFCFCFC, 0xF0F0F0 } : new uint[] { 0xFFFFFF, 0xE9E8E9 };
        switch (c)
        {
            case U.Blue: return gate ? new uint[] { 0x0090FF, 0x0288FB } : new uint[] { 0x62A6F8, 0x3B86F7 };
            case U.Green: return gate ? new uint[] { 0x41D162, 0x35C659 } : new uint[] { 0x8AD98B, 0x65C566 };
            case U.Gray: return gate ? new uint[] { 0x9C9CA1, 0x8E8E93 } : new uint[] { 0xB0AFB4, 0x8E8E93 };
            case U.Dark: return gate ? new uint[] { 0x0A0B0A, 0x000000 } : new uint[] { 0x333333, 0x000000 };
            case U.Teal: case U.Cyan: return gate ? new uint[] { 0x1ECAF1, 0x05BEE5 } : new uint[] { 0x7DD3F4, 0x56BCE4 };
            case U.Red: return gate ? new uint[] { 0xFF3E41, 0xFC393D } : new uint[] { 0xED706C, 0xEB4D45 };
            case U.Pink: return gate ? new uint[] { 0xFF335D, 0xFC2F55 } : new uint[] { 0xED6D81, 0xEB465C };
            case U.Indigo: return gate ? new uint[] { 0x6B5FFF, 0x6156F1 } : new uint[] { 0x857CF7, 0x6258EF };
        }
        Func<uint, uint> li = v => Math.Min(255u, v + 28); return new[] { li(c >> 16 & 255) << 16 | li(c >> 8 & 255) << 8 | li(c & 255), c };
    }

    // The tile with its sign, or null when the sign comes from the icon font.
    public static FrameworkElement For(int glyph, uint color, double size)
    {
        string app; if (Apps.TryGetValue(glyph, out app)) { var f = Path.Combine(App.Dir, "icons", app + ".png"); if (File.Exists(f)) { long k = -glyph; ImageSource s; if (!made.TryGetValue(k, out s)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; b.DecodePixelWidth = 128; b.UriSource = new Uri(f); b.EndInit(); b.Freeze(); made[k] = s = b; } var i = U.Pic(s, size); i.VerticalAlignment = VerticalAlignment.Center; return i; } glyph = glyph == Contacts ? 0xE77B : glyph == Calendar ? 0xEC92 : glyph == FindMy ? Place : 0xE722; }
        bool siri = glyph == 0xE99A; if (!siri && !All.ContainsKey(glyph) && glyph != 0xE771) return null;
        long key = (long)glyph << 33 | (long)color << 1 | (U.Look == 0 ? 1L : 0L); ImageSource d; if (!made.TryGetValue(key, out d)) made[key] = d = siri ? Siri() : Draw(glyph, color);
        return new Image { Source = d, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
    }

    // For the self-check: every sign must draw; one picture shows them all.
    public static void Sheet(string file)
    {
        var w = new WrapPanel { Width = 1100, Background = Brushes.WhiteSmoke }; var tone = new Dictionary<int, uint> { { 0xE713, U.Gray }, { 0xE83F, U.Green }, { Looks, U.Dark }, { 0xE90E, U.Dark }, { LockDots, U.Dark }, { IslandBar, U.Dark }, { 0xEA8F, U.Red }, { 0xE767, U.Pink }, { 0xE708, U.Indigo }, { 0xE916, U.Indigo }, { 0xE771, U.Teal }, { 0xE8B7, U.Cyan }, { Saver, U.Cyan }, { 0xE720, U.Orange } };
        foreach (var g in All.Keys.Concat(new[] { 0xE771, 0xE99A }).Concat(Apps.Keys)) { uint c; var e = For(g, tone.TryGetValue(g, out c) ? c : g == 0xE721 || g == 0xE9E9 || g == 0xE895 || g == 0xEDA2 || g == 0xE749 || g == 0xEFA5 || g == 0xE765 || g == 0xE7F8 || g == 0xEA37 ? U.Gray : U.Blue, 98); if (e == null) throw new InvalidOperationException("sign " + g.ToString("X")); e.Margin = new Thickness(6); w.Children.Add(e); }
        w.Measure(new Size(1100, 5000)); w.Arrange(new Rect(w.DesiredSize)); w.UpdateLayout(); var r = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(w); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); using (var o = File.Create(file)) p.Save(o);
    }

    static Brush Fall(string c) { var p = c.Split('>'); if (p.Length == 1) return Solid(p[0]); var b = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(p[0]), (Color)ColorConverter.ConvertFromString(p[1]), 90); b.Freeze(); return b; }
    static Brush Solid(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    static double N(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
    static readonly RectangleGeometry Square = new RectangleGeometry(new Rect(0, 0, 100, 100), 25, 25);
    static ImageSource Done(DrawingGroup g) { var i = new DrawingImage(g); i.Freeze(); return i; }

    static Geometry Shape(string s)
    {
        var p = s.Split(' '); switch (s[0])
        {
            case 'R': return new RectangleGeometry(new Rect(N(p[1]), N(p[2]), N(p[3]), N(p[4])), N(p[5]), N(p[5]));
            case 'O': return new EllipseGeometry(new Point(N(p[1]), N(p[2])), N(p[3]), N(p[3]));
            case 'A': { double x = N(p[1]), y = N(p[2]), r = N(p[3]), a = N(p[4]) * Math.PI / 180, dx = r * Math.Sin(a), dy = r * Math.Cos(a); return Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M{0},{1}A{2},{2},0,1,1,{3},{1}", x - dx, y + dy, r, x + dx)); }
            case 'T': return Gear(N(p[1]), N(p[2]), N(p[3]));
        }
        return Geometry.Parse(s);
    }
    // 24 teeth, a ring and three spokes.
    static Geometry Gear(double x, double y, double k)
    {
        Func<double, double, Point> at = (r, a) => new Point(x + r * k * Math.Cos(a), y + r * k * Math.Sin(a)); Geometry all = Geometry.Combine(new EllipseGeometry(new Point(x, y), 33.5 * k, 33.5 * k), new EllipseGeometry(new Point(x, y), 28 * k, 28 * k), GeometryCombineMode.Exclude, null);
        var more = new GeometryGroup { FillRule = FillRule.Nonzero }; for (int i = 0; i < 24; i++) { double a = i * Math.PI / 12; more.Children.Add(new PathGeometry(new[] { new PathFigure(at(32, a - .085), new[] { new PolyLineSegment(new[] { at(39.5, a - .05), at(39.5, a + .05), at(32, a + .085) }, true) }, true) })); }
        for (int i = 0; i < 3; i++) { double a = i * Math.PI * 2 / 3; more.Children.Add(new LineGeometry(at(3, a), at(30, a)).GetWidenedPathGeometry(new Pen(Brushes.Black, 4.4 * k))); } more.Children.Add(new EllipseGeometry(new Point(x, y), 5 * k, 5 * k));
        return Geometry.Combine(Geometry.Combine(all, more, GeometryCombineMode.Union, null), new EllipseGeometry(new Point(x, y), 1.8 * k, 1.8 * k), GeometryCombineMode.Exclude, null);
    }

    static Pen Line(Brush b, double w) { return new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; }
    static ImageSource Draw(int glyph, uint color)
    {
        var g = new DrawingGroup(); var t = Tile(glyph, color); string top = "#" + t[0].ToString("X6"), low = "#" + t[1].ToString("X6"); var mid = Solid("#" + ((t[0] >> 1 & 0x7F7F7F) + (t[1] >> 1 & 0x7F7F7F)).ToString("X6"));
        using (var dc = g.Open())
        {
            dc.DrawGeometry(Fall(top + ">" + low), null, Square); if (Pale.Contains(glyph)) dc.DrawRoundedRectangle(null, new Pen(Solid("#1E000000"), 1.4), new Rect(.7, .7, 98.6, 98.6), 24.3, 24.3); else if (color == U.Dark) dc.DrawRoundedRectangle(null, new Pen(Solid("#40FFFFFF"), 1.6), new Rect(.8, .8, 98.4, 98.4), 24.2, 24.2);
            if (glyph == '@') { var f = new FormattedText("@", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 72, Brushes.White); var o = f.BuildGeometry(new Point()); var r = o.Bounds; o.Transform = new TranslateTransform(50 - r.X - r.Width / 2, 51 - r.Y - r.Height / 2); dc.DrawGeometry(Brushes.White, null, o); }
            else if (glyph == 0xE771) for (int i = 0; i < 8; i++) { var leaf = Geometry.Parse("M50,43C44,36,39.5,31,39.5,24.5A10.5,10.5,0,0,1,60.5,24.5C60.5,31,56,36,50,43Z").Clone(); leaf.Transform = new RotateTransform(45 * i, 50, 50); dc.DrawGeometry(null, Line(Brushes.White, 3.8), leaf); if (i == 0) dc.DrawEllipse(null, Line(Brushes.White, 3.2), new Point(50, 50), 4.6, 4.6); }
            else foreach (var part in All[glyph].Split('|'))
            {
                int c = part.IndexOf(':'); var how = part.Substring(0, c); int n = 1; while (n < how.Length && (char.IsDigit(how[n]) || how[n] == '.')) n++; double w = n > 1 ? N(how.Substring(1, n - 1)) : 0; var ink = how.Substring(n); var b = ink == "" ? Brushes.White : ink == "@" ? mid : Fall(ink);
                dc.DrawGeometry(how[0] == 'S' ? null : b, w > 0 ? Line(b, w) : null, Shape(part.Substring(c + 1)));
            }
        }
        return Done(g);
    }

    // Siri: a dark glass ball in macOS 27, the seven loops of Apple Intelligence in macOS 26.
    static ImageSource Siri()
    {
        var g = new DrawingGroup(); using (var dc = g.Open())
        {
            if (U.Look == 0)
            {
                dc.DrawGeometry(Fall("#FFFFFF>#F1F1F1"), new Pen(Solid("#1E000000"), 1.2), Square); var ball = new EllipseGeometry(new Point(50, 50), 39, 39); dc.PushClip(ball);
                dc.DrawGeometry(Fall("#1F2126>#5A5C62"), null, ball); var low = "M8,47C22,35,34,41,50,49C64,56,80,58,92,44"; dc.DrawGeometry(Fall("#8B8D93>#E6E7EA"), null, Geometry.Parse(low + "V92H8Z"));
                dc.PushTransform(new TranslateTransform(0, -2)); dc.DrawGeometry(null, Line(Solid("#B0FF9A5A"), 3), Geometry.Parse(low)); dc.Pop(); dc.PushTransform(new TranslateTransform(0, 2)); dc.DrawGeometry(null, Line(Solid("#B06FC4FF"), 3), Geometry.Parse(low)); dc.Pop(); dc.DrawGeometry(null, Line(Brushes.White, 3.4), Geometry.Parse(low)); dc.Pop();
                dc.DrawGeometry(null, new Pen(Solid("#33000000"), 1.2), ball);
            }
            else
            {
                dc.DrawGeometry(new LinearGradientBrush(U.C(0xF3A73F), U.C(0xEE4F74), new Point(0, .2), new Point(1, .1)), null, Square); var blue = new LinearGradientBrush(new GradientStopCollection { new GradientStop(U.C(0x5DB8F2, 0), .25), new GradientStop(U.C(0x6FB6F5, 255), .95) }, new Point(.6, 0), new Point(.35, 1)); dc.DrawGeometry(blue, null, Square);
                dc.DrawGeometry(new RadialGradientBrush(U.C(0xC98BF7, 255), U.C(0xC98BF7, 0)) { Center = new Point(1, .85), GradientOrigin = new Point(1, .85), RadiusX = .6, RadiusY = .6 }, null, Square);
                var s = new StringBuilder(); for (int i = 0; i <= 280; i++) { double a = i * Math.PI * 4 / 280, r = 28 + 5.6 * Math.Cos(3.5 * a); s.AppendFormat(CultureInfo.InvariantCulture, "{0}{1:0.##},{2:0.##}", i == 0 ? "M" : "L", 50 + r * Math.Sin(a), 50 - r * Math.Cos(a)); }
                dc.DrawGeometry(null, Line(Brushes.White, 3.8), Geometry.Parse(s + "Z"));
            }
        }
        return Done(g);
    }
}
