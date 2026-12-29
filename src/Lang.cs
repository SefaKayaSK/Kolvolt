using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Kolvolt
{
    /// <summary>Turkish and English texts. Starts in the language of Windows unless the user has picked one.</summary>
    static class Lang
    {
        public static bool English { get; private set; }

        public static void Load()
        {
            string saved = Settings.GetLanguage();
            English = (saved ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) != "tr";
        }

        public static void Choose(bool english)
        {
            English = english;
            Settings.SetLanguage(english ? "en" : "tr");
        }

        public static string T(string tr, string en) { return English ? en : tr; }

        public static string Percent(int p) { return English ? p + "%" : "%" + p; }

        /// <summary>The text of the tray icon. Windows takes at most 63 letters, so four pads get the short form.</summary>
        public static string Tray(ICollection<KeyValuePair<int, string>> pads)
        {
            const int longest = 63;
            if (pads.Count == 0) return T("Kolvolt: bağlı kol yok", "Kolvolt: no controller connected");
            string text = string.Join(", ", pads.Select(p => T("Kol ", "Controller ") + p.Key + " " + p.Value));
            if (text.Length > longest) text = "Kolvolt: " + string.Join(", ", pads.Select(p => p.Key + ": " + p.Value));
            return text.Length > longest ? text.Substring(0, longest) : text;
        }

        /// <summary>Texts of the windows by resource key: Turkish, English.</summary>
        public static readonly Dictionary<string, string[]> Window = new Dictionary<string, string[]>
        {
            { "T.Custom", new[] { "Özel", "Custom" } },
            { "T.CustomTip", new[] { "Listede olmayan bir renk seç", "Pick a color that is not in the list" } },
            { "T.Light", new[] { "Işık rengi", "Light" } },
            { "T.Xbox", new[] { "Oyunlara Xbox kolu olarak göster", "Show to games as an Xbox controller" } },
            { "T.Buzz", new[] { "Titret", "Vibrate" } },
            { "T.BuzzTip", new[] { "Hangi kol olduğunu anlamak için kısa bir titreşim gönderir", "Sends a short vibration so you can tell which controller this is" } },
            { "T.Empty", new[] { "Bağlı kol yok", "No controller connected" } },
            { "T.EmptyHelp", new[] { "Kolu açmak için PS tuşuna bas ya da USB kablosunu tak. Kol bulununca burada görünür.",
                "Press the PS button to turn your controller on, or plug in its USB cable. It shows up here once found." } },
            { "T.Driver", new[] { "Xbox kolu sürücüsü kurulu değil", "Xbox controller driver is not installed" } },
            { "T.DriverHelp", new[] { "Şarj ve ışık rengi çalışır, ama oyunlar kolunu Xbox kolu olarak göremez. Ücretsiz ViGEmBus sürücüsünü kurunca burası kendiliğinden kaybolur.",
                "Battery and light color work, but games cannot see your controller as an Xbox one. Install the free ViGEmBus driver and this notice goes away by itself." } },
            { "T.DriverGet", new[] { "Sürücüyü indir", "Download driver" } },
            { "T.DriverTip", new[] { "ViGEmBus'ın resmi GitHub sayfasını açar", "Opens the official ViGEmBus page on GitHub" } },
            { "T.Footer", new[] { "Oynarken bu uygulama açık kalmalı. Simge durumuna küçültünce saatin yanına iner. Oyun bir basışı iki kez algılarsa \"Çift basışı önle\"yi aç.",
                "Keep this app open while you play. Minimizing it moves it next to the clock. If a game registers each press twice, turn on \"Prevent double presses\"." } },
            { "T.Off", new[] { "Kapat", "Turn off" } },
            { "T.OffTip", new[] { "Bluetooth kolunu kapatır, PS tuşuyla yeniden açılır", "Turns the Bluetooth controller off. The PS button turns it back on" } },
            { "T.Settings", new[] { "Ayarlar", "Settings" } },
            { "T.NavPads", new[] { "Kollar", "Controllers" } },
            { "T.NavMap", new[] { "Tuşlar", "Buttons" } },
            { "T.NavSticks", new[] { "Çubuklar", "Sticks" } },
            { "T.NavTouch", new[] { "Dokunmatik", "Touchpad" } },
            { "T.NavGeneral", new[] { "Genel", "General" } },
            { "T.GamePick", new[] { "Hangi oyunun ayarı", "Which game to set up" } },
            { "T.AddGame", new[] { "Oyun ekle", "Add game" } },
            { "T.RemoveGame", new[] { "Sil", "Remove" } },
            { "T.GameHelp", new[] { "Tuşlar, çubuklar ve dokunmatik yüzey her oyunda ayrı olabilir. Oyun öne gelince kendi ayarı devreye girer.", "Buttons, sticks and touchpad can differ per game. A game's own settings apply while it is in front." } },
            { "T.Touch", new[] { "Dokunmatik yüzeyle fare", "Touchpad as a mouse" } },
            { "T.TouchHelp", new[] { "Dokun: sol tık. İki parmakla dokun: sağ tık. İki parmakla sürükle: kaydır.", "Tap: left click. Two-finger tap: right click. Two-finger drag: scroll." } },
            { "T.Speed", new[] { "İmleç hızı", "Pointer speed" } },
            { "T.Drift", new[] { "Çubuk kayması", "Stick drift" } },
            { "T.DriftHelp", new[] { "Çubuğa dokunmadan karakter yürüyorsa, durana kadar artır. Gereğinden yüksek değer küçük hareketleri yutar.", "If your character moves on its own, raise this until it stops. Going higher than needed swallows small movements." } },
            { "T.Left", new[] { "Sol çubuk", "Left stick" } },
            { "T.Right", new[] { "Sağ çubuk", "Right stick" } },
            { "T.Map", new[] { "Tuş haritası", "Button mapping" } },
            { "T.MapHelp", new[] { "Değiştirmek için koldaki bir tuşa ya da etiketine tıkla. Etikette önce PS4 tuşu, sonra oyunun gördüğü Xbox tuşu yazar.", "Click a button on the controller, or its label, to change it. Labels show the PS4 button, then the Xbox button the game sees." } },
            { "T.Reset", new[] { "Sıfırla", "Reset" } },
            { "T.Idle", new[] { "Boşta kalan kolu kapat", "Turn off idle controllers" } },
            { "T.IdleHelp", new[] { "Yalnızca Bluetooth. PS tuşu yeniden açar.", "Bluetooth only. The PS button turns them back on." } },
            { "T.Hide", new[] { "Çift basışı önle (deneysel)", "Prevent double presses (experimental)" } },
            { "T.HideHelp", new[] { "PS4 kolunu oyunlardan gizler, yalnızca Xbox kolu görünür. Açtıktan sonra oyunu yeniden başlat.", "Hides the PS4 controller from games, so they only see the Xbox one. Restart the game after turning this on." } },
            { "T.HideGet", new[] { "HidHide'ı indir", "Download HidHide" } },
            { "T.UpdateTip", new[] { "Yeni sürümü indirip kurar. Kolvolt kısa süre kapanır ve kendiliğinden yeniden açılır", "Downloads and installs the new version. Kolvolt closes for a moment and opens again by itself" } },
            { "T.HideGetTip", new[] { "HidHide'ın resmi GitHub sayfasını açar", "Opens the official HidHide page on GitHub" } }
        };
    }
}
