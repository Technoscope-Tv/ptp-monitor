// Technoscope PTP Monitor
// by Kamil Özgen · Technoscope — MIT License
// Ağdaki PTP (IEEE 1588) saatlerini izler; isteğe bağlı test amaçlı PTP master (Windows, .NET Framework 4.x)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("PTP Monitor")]
[assembly: AssemblyProduct("Technoscope PTP Monitor")]
[assembly: AssemblyCompany("Kamil Özgen · Technoscope")]
[assembly: AssemblyCopyright("© 2026 Kamil Özgen · Technoscope")]
[assembly: AssemblyDescription("PTP (IEEE 1588) izleme aracı: ST 2110, AES67, Dante")]
[assembly: AssemblyVersion("4.0.0.0")]
[assembly: AssemblyFileVersion("4.0.0.0")]

namespace Technoscope
{
    static class Dil
    {
        public static int K;
        public static readonly string[] Kodlar = { "tr", "en", "de" };
        public static readonly string[] Adlar = { "Türkçe", "English", "Deutsch" };
        public static string T(string tr, string en, string de) { return K == 1 ? en : K == 2 ? de : tr; }
        public static System.Globalization.CultureInfo Kultur { get { return new System.Globalization.CultureInfo(K == 1 ? "en-US" : K == 2 ? "de-DE" : "tr-TR"); } }

        // Kayıtlı dil; yoksa Windows'un dili
        public static void Yukle(string dosya)
        {
            string w = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            K = w == "tr" ? 0 : w == "de" ? 2 : 1;
            try
            {
                if (File.Exists(dosya))
                    foreach (var s in File.ReadAllLines(dosya, Encoding.UTF8))
                        if (s.StartsWith("AYAR|dil|")) { int i = Array.IndexOf(Kodlar, s.Substring(9)); if (i >= 0) K = i; }
            }
            catch { }
        }
    }


    // Koyu / açık tema. İlk açılışta Windows'un temasına uyar, sonra seçim hatırlanır.
    static class Tema
    {
        public static bool Koyu;

        public static Color Zemin { get { return Koyu ? Color.FromArgb(28, 30, 34) : Color.FromArgb(244, 247, 251); } }
        public static Color Yuzey { get { return Koyu ? Color.FromArgb(38, 41, 46) : Color.White; } }
        public static Color Giris { get { return Koyu ? Color.FromArgb(22, 24, 28) : Color.White; } }
        public static Color Dugme { get { return Koyu ? Color.FromArgb(54, 58, 66) : SystemColors.Control; } }
        public static Color Kenar { get { return Koyu ? Color.FromArgb(78, 84, 94) : Color.FromArgb(200, 205, 212); } }
        public static Color Metin { get { return Koyu ? Color.FromArgb(228, 232, 238) : Color.FromArgb(40, 50, 65); } }
        public static Color Ikincil { get { return Koyu ? Color.FromArgb(160, 170, 185) : Color.FromArgb(60, 70, 85); } }
        public static Color Yesil { get { return Koyu ? Color.FromArgb(95, 210, 135) : Color.FromArgb(20, 130, 70); } }
        public static Color Kirmizi { get { return Koyu ? Color.FromArgb(255, 120, 120) : Color.FromArgb(200, 40, 40); } }
        public static Color SatirDolu { get { return Koyu ? Color.FromArgb(82, 40, 42) : Color.FromArgb(253, 228, 225); } }
        public static Color SatirBos { get { return Koyu ? Color.FromArgb(30, 66, 46) : Color.FromArgb(226, 245, 233); } }
        public static readonly Color Mavi = Color.FromArgb(30, 144, 255);
        public static readonly Color Baslik = Color.FromArgb(8, 16, 32);

        // Kayıtlı tema; yoksa Windows'un "uygulama modu"
        public static void Yukle(string dosya)
        {
            Koyu = false;
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    if (v is int) Koyu = (int)v == 0;
                }
            }
            catch { }
            try
            {
                if (File.Exists(dosya))
                    foreach (var s in File.ReadAllLines(dosya, Encoding.UTF8))
                        if (s.StartsWith("AYAR|tema|")) Koyu = s.Substring(10) == "koyu";
            }
            catch { }
        }

        public static string AyarSatiri() { return "AYAR|tema|" + (Koyu ? "koyu" : "acik"); }

        // Başlıktaki ☾ / ☀ düğmesi
        public static Button Dugmesi(Point konum, Action degisti)
        {
            var b = new Button
            {
                Text = Koyu ? "☀" : "☾", Location = konum, Size = new Size(30, 24), Tag = "sabit",
                FlatStyle = FlatStyle.Flat, BackColor = Baslik, ForeColor = Color.White, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Symbol", 10f), TabStop = false
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 120);
            new ToolTip().SetToolTip(b, Koyu ? Dil.T("Açık tema", "Light theme", "Helles Design") : Dil.T("Koyu tema", "Dark theme", "Dunkles Design"));
            b.Click += (o, e) => { Koyu = !Koyu; degisti(); };
            return b;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);

        static void TutamactaCalistir(Control c, Action<Control> is_)
        {
            if (c.IsHandleCreated) { try { is_(c); } catch { } }
            else c.HandleCreated += (o, e) => { try { is_(c); } catch { } };
        }

        // Pencereyi ve içindeki her şeyi seçili temaya boya
        public static void Uygula(Form f)
        {
            f.BackColor = Zemin; f.ForeColor = Metin;
            if (Koyu)
                TutamactaCalistir(f, c =>
                {
                    int v = 1;
                    if (DwmSetWindowAttribute(c.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(c.Handle, 19, ref v, 4);
                });
            foreach (Control c in f.Controls) Boya(c);
        }

        static void KoyuKaydirma(Control c)
        {
            if (Koyu) TutamactaCalistir(c, k => SetWindowTheme(k.Handle, "DarkMode_Explorer", null));
        }

        static void Boya(Control c)
        {
            if ("baslik".Equals(c.Tag) || "sabit".Equals(c.Tag)) return;
            if (c is Button)
            {
                var b = (Button)c;
                if (Koyu) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Dugme; b.ForeColor = Metin; b.FlatAppearance.BorderColor = Kenar; }
            }
            else if (c is TextBox)
            {
                c.BackColor = Giris; c.ForeColor = Metin;
                if (Koyu) ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
                KoyuKaydirma(c);
            }
            else if (c is ComboBox)
            {
                c.BackColor = Giris; c.ForeColor = Metin;
                if (Koyu) ((ComboBox)c).FlatStyle = FlatStyle.Flat;
            }
            else if (c is ListBox) { c.BackColor = Giris; c.ForeColor = Metin; if (Koyu) ((ListBox)c).BorderStyle = BorderStyle.FixedSingle; KoyuKaydirma(c); }
            else if (c is ListView) { c.BackColor = Giris; c.ForeColor = Metin; ListeBasligi((ListView)c); KoyuKaydirma(c); }
            else if (c is GroupBox) { c.ForeColor = Metin; if (Koyu) ((GroupBox)c).FlatStyle = FlatStyle.Flat; }
            else if (c is CheckBox || c is RadioButton) c.ForeColor = Metin;
            else if (c is LinkLabel) { }
            else if (c is Label) c.ForeColor = c.ForeColor.ToArgb() == Color.FromArgb(60, 70, 85).ToArgb() ? Ikincil : Metin;
            else if (c is NumericUpDown) { c.BackColor = Giris; c.ForeColor = Metin; if (Koyu) ((NumericUpDown)c).BorderStyle = BorderStyle.FixedSingle; }
            else if (c is UserControl || c is Panel) c.BackColor = Yuzey;
            foreach (Control k in c.Controls) Boya(k);
        }

        // Koyu temada liste başlıklarını da koyu çiz
        static void ListeBasligi(ListView lv)
        {
            if (!Koyu) return;
            lv.OwnerDraw = true;
            lv.DrawColumnHeader += (o, e) =>
            {
                using (var b = new SolidBrush(Dugme)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(Kenar)) e.Graphics.DrawLine(p, e.Bounds.Right - 1, e.Bounds.Top + 3, e.Bounds.Right - 1, e.Bounds.Bottom - 4);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, lv.Font, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), Metin,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += (o, e) => e.DrawDefault = true;
            lv.DrawSubItem += (o, e) => e.DrawDefault = true;
        }
    }


    // Basit .xlsx yazıcı (ek kütüphane gerektirmez), bir ya da birden fazla sayfa
    class ExcelSayfa
    {
        public string Ad;
        public List<string[]> Satirlar = new List<string[]>();
        public List<int[]> Stiller = new List<int[]>();
        public double[] Genislik;
        public int BaslikSatiri = 2;
        // Stil: 0 normal, 1 başlık, 2 sütun başlığı, 3 kırmızı, 4 yeşil, 5 kalın, 6 mavi, 7 sarı
        public void Ekle(int stil, params string[] hucreler)
        {
            var s = new string[Genislik.Length];
            for (int i = 0; i < s.Length; i++) s[i] = i < hucreler.Length ? hucreler[i] ?? "" : "";
            Satirlar.Add(s); Stiller.Add(Enumerable.Repeat(stil, s.Length).ToArray());
        }
    }

    static class Excel
    {
        static string Xml(string s)
        {
            return System.Security.SecurityElement.Escape(s ?? "");
        }

        // 0 → A, 25 → Z, 26 → AA
        public static string Sutun(int i)
        {
            string s = "";
            for (i++; i > 0; i = (i - 1) / 26) s = (char)('A' + (i - 1) % 26) + s;
            return s;
        }

        public static void XlsxYaz(string yol, List<string[]> satirlar, List<int[]> stiller, double[] genislik, int baslikSatiri, string sayfa)
        {
            XlsxYaz(yol, new List<ExcelSayfa> { new ExcelSayfa { Ad = sayfa, Satirlar = satirlar, Stiller = stiller, Genislik = genislik, BaslikSatiri = baslikSatiri } });
        }

        static string SayfaXml(ExcelSayfa p)
        {
            string son = Sutun(p.Genislik.Length - 1);
            int n = Math.Max(p.Satirlar.Count, p.BaslikSatiri);
            var sh = new StringBuilder();
            sh.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sh.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            if (p.BaslikSatiri > 0)
                sh.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"" + p.BaslikSatiri + "\" topLeftCell=\"A" + (p.BaslikSatiri + 1) + "\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            sh.Append("<cols>");
            for (int i = 0; i < p.Genislik.Length; i++)
                sh.Append("<col min=\"" + (i + 1) + "\" max=\"" + (i + 1) + "\" width=\"" + p.Genislik[i].ToString(System.Globalization.CultureInfo.InvariantCulture) + "\" customWidth=\"1\"/>");
            sh.Append("</cols><sheetData>");
            for (int r = 0; r < p.Satirlar.Count; r++)
            {
                sh.Append("<row r=\"" + (r + 1) + "\"" + (r == 0 ? " ht=\"22\" customHeight=\"1\"" : "") + ">");
                for (int c = 0; c < p.Satirlar[r].Length; c++)
                {
                    string adr = Sutun(c) + (r + 1);
                    int st = r < p.Stiller.Count && c < p.Stiller[r].Length ? p.Stiller[r][c] : 0;
                    sh.Append("<c r=\"" + adr + "\" s=\"" + st + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + Xml(p.Satirlar[r][c]) + "</t></is></c>");
                }
                sh.Append("</row>");
            }
            sh.Append("</sheetData>");
            if (p.BaslikSatiri > 0) sh.Append("<autoFilter ref=\"A" + p.BaslikSatiri + ":" + son + n + "\"/>");
            sh.Append("<pageMargins left=\"0.5\" right=\"0.5\" top=\"0.6\" bottom=\"0.6\" header=\"0.3\" footer=\"0.3\"/>");
            sh.Append("<pageSetup orientation=\"landscape\" fitToWidth=\"1\" fitToHeight=\"0\"/>");
            sh.Append("</worksheet>");
            return sh.ToString();
        }

        static string SayfaAdi(string ad, HashSet<string> kullanilan)
        {
            string s = Regex.Replace(ad ?? "Sayfa", @"[\[\]\*\?/\\:]", "-");
            if (s.Length > 31) s = s.Substring(0, 31);
            string a = s; int k = 2;
            while (!kullanilan.Add(a.ToLowerInvariant())) a = (s.Length > 28 ? s.Substring(0, 28) : s) + " " + k++;
            return a;
        }

        public static void XlsxYaz(string yol, List<ExcelSayfa> sayfalar)
        {
            string stil =
"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
"<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
"<fonts count=\"4\">" +
"<font><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +
"<font><b/><sz val=\"14\"/><color rgb=\"FF1F4E79\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +
"<font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +
"<font><b/><sz val=\"11\"/><name val=\"Calibri\"/><family val=\"2\"/></font>" +
"</fonts>" +
"<fills count=\"7\">" +
"<fill><patternFill patternType=\"none\"/></fill>" +
"<fill><patternFill patternType=\"gray125\"/></fill>" +
"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1F4E79\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFADBD8\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFE2F0D9\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDDEBF7\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
"<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFF2CC\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
"</fills>" +
"<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
"<border><left style=\"thin\"><color rgb=\"FFD0D0D0\"/></left><right style=\"thin\"><color rgb=\"FFD0D0D0\"/></right><top style=\"thin\"><color rgb=\"FFD0D0D0\"/></top><bottom style=\"thin\"><color rgb=\"FFD0D0D0\"/></bottom><diagonal/></border></borders>" +
"<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
"<cellXfs count=\"8\">" +
"<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
"<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
"<xf numFmtId=\"0\" fontId=\"2\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
"<xf numFmtId=\"0\" fontId=\"0\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyFill=\"1\" applyBorder=\"1\"/>" +
"<xf numFmtId=\"0\" fontId=\"0\" fillId=\"4\" borderId=\"1\" xfId=\"0\" applyFill=\"1\" applyBorder=\"1\"/>" +
"<xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
"<xf numFmtId=\"0\" fontId=\"0\" fillId=\"5\" borderId=\"1\" xfId=\"0\" applyFill=\"1\" applyBorder=\"1\"/>" +
"<xf numFmtId=\"0\" fontId=\"0\" fillId=\"6\" borderId=\"1\" xfId=\"0\" applyFill=\"1\" applyBorder=\"1\"/>" +
"</cellXfs>" +
"<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
"</styleSheet>";

            var tipler = new StringBuilder(
"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
"<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
"<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
"<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
"<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
"<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            for (int i = 0; i < sayfalar.Count; i++)
                tipler.Append("<Override PartName=\"/xl/worksheets/sheet" + (i + 1) + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            tipler.Append("</Types>");
            string kokRels =
"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
"<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
"</Relationships>";
            var kitap = new StringBuilder(
"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
"<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
            var adlar = new List<string>(); var kullanilan = new HashSet<string>();
            for (int i = 0; i < sayfalar.Count; i++)
            {
                adlar.Add(SayfaAdi(sayfalar[i].Ad, kullanilan));
                kitap.Append("<sheet name=\"" + Xml(adlar[i]) + "\" sheetId=\"" + (i + 1) + "\" r:id=\"rId" + (i + 1) + "\"/>");
            }
            kitap.Append("</sheets><definedNames>");
            for (int i = 0; i < sayfalar.Count; i++)
            {
                var p = sayfalar[i];
                if (p.BaslikSatiri <= 0) continue;
                kitap.Append("<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"" + i + "\" hidden=\"1\">'" + Xml(adlar[i].Replace("'", "''")) + "'!$A$" + p.BaslikSatiri + ":$" + Sutun(p.Genislik.Length - 1) + "$" + Math.Max(p.Satirlar.Count, p.BaslikSatiri) + "</definedName>");
            }
            kitap.Append("</definedNames></workbook>");
            var kitapRels = new StringBuilder(
"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (int i = 0; i < sayfalar.Count; i++)
                kitapRels.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>");
            kitapRels.Append("<Relationship Id=\"rId" + (sayfalar.Count + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
            kitapRels.Append("</Relationships>");

            string gecici = yol + ".yaziliyor";
            if (File.Exists(gecici)) File.Delete(gecici);
            using (var fs = new FileStream(gecici, FileMode.Create))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Action<string, string> ekle = (ad, icerik) =>
                {
                    var e = zip.CreateEntry(ad, CompressionLevel.Optimal);
                    using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(icerik);
                };
                ekle("[Content_Types].xml", tipler.ToString());
                ekle("_rels/.rels", kokRels);
                ekle("xl/workbook.xml", kitap.ToString());
                ekle("xl/_rels/workbook.xml.rels", kitapRels.ToString());
                ekle("xl/styles.xml", stil);
                for (int i = 0; i < sayfalar.Count; i++) ekle("xl/worksheets/sheet" + (i + 1) + ".xml", SayfaXml(sayfalar[i]));
            }
            if (File.Exists(yol)) File.Delete(yol);
            File.Move(gecici, yol);
        }
    }


    // ================= Hassas saat =================
    static class Zaman
    {
        [DllImport("kernel32.dll")] static extern void GetSystemTimePreciseAsFileTime(out long ft);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        static int durum; // 0 bilinmiyor, 1 var, 2 yok
        public static DateTime Simdi()
        {
            if (durum != 2)
            {
                try { long f; GetSystemTimePreciseAsFileTime(out f); durum = 1; return DateTime.FromFileTimeUtc(f); }
                catch { durum = 2; }
            }
            return DateTime.UtcNow;
        }
        public static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public static double Unix(DateTime t) { return (t - Epoch).Ticks / 1e7; }
        public static void Hassas(bool ac) { try { if (ac) timeBeginPeriod(1); else timeEndPeriod(1); } catch { } }
    }

    // ================= PTP mesajı =================
    class PtpMesaj
    {
        public int Surum;              // 1 (IEEE 1588-2002) veya 2 (IEEE 1588-2008)
        public int Tur;                // v2 messageType; v1 control alanı v2 karşılığına çevrilir
        public int Domain = -1;        // v2 domainNumber (v1: -1)
        public string Altalan = "";    // v1 subdomain (ör. _DFLT)
        public int SdoId;              // transportSpecific / majorSdoId
        public bool IkiAdim;
        public string ClockId = "";
        public int Port;
        public int Sira;
        public int LogAralik;
        public bool GmVar;
        public string GmId = "";
        public int Oncelik1 = -1, Oncelik2 = -1, Sinif = -1, Dogruluk = -1, Varyans = -1, Adim = -1, ZamanKaynagi = -1, UtcFark = int.MinValue;
        public int V1Stratum = -1;
        public string V1Kimlik = "";
        public bool V1Tercih;
        public long Saniye = -1;
        public long Nano;
        public string IstekKimlik = "";   // Delay_Req / Delay_Resp için
        public int IstekPort;
    }

    static class Ptp
    {
        public const int Sync = 0, DelayReq = 1, PdelayReq = 2, PdelayResp = 3, FollowUp = 8, DelayResp = 9, PdelayRespFU = 10, Announce = 11, Signaling = 12, Management = 13;
        public const int OlayPort = 319, GenelPort = 320;
        public static readonly string[] Gruplar = { "224.0.1.129", "224.0.1.130", "224.0.1.131", "224.0.1.132", "224.0.0.107" };

        static long U48(byte[] b, int i) { long v = 0; for (int k = 0; k < 6; k++) v = (v << 8) | b[i + k]; return v; }
        static long U32(byte[] b, int i) { return ((long)b[i] << 24) | ((long)b[i + 1] << 16) | ((long)b[i + 2] << 8) | b[i + 3]; }
        static int U16(byte[] b, int i) { return (b[i] << 8) | b[i + 1]; }

        public static string Id(byte[] b, int i, int n)
        {
            var sb = new StringBuilder();
            for (int k = 0; k < n; k++) { if (k > 0) sb.Append(':'); sb.Append(b[i + k].ToString("X2")); }
            return sb.ToString();
        }

        public static string TurAdi(int t)
        {
            switch (t)
            {
                case Sync: return "Sync"; case DelayReq: return "Delay_Req"; case PdelayReq: return "Pdelay_Req"; case PdelayResp: return "Pdelay_Resp";
                case FollowUp: return "Follow_Up"; case DelayResp: return "Delay_Resp"; case PdelayRespFU: return "Pdelay_Resp_FU"; case Announce: return "Announce";
                case Signaling: return "Signaling"; case Management: return "Management"; default: return "0x" + t.ToString("X");
            }
        }

        // Ham UDP yükünü çözer. PTP değilse null.
        public static PtpMesaj Coz(byte[] b, int n)
        {
            if (b == null || n < 34) return null;
            if ((b[1] & 0x0F) == 2)
            {
                var m = new PtpMesaj { Surum = 2, Tur = b[0] & 0x0F, SdoId = b[0] >> 4, Domain = b[4], IkiAdim = (b[6] & 0x02) != 0 };
                m.ClockId = Id(b, 20, 8); m.Port = U16(b, 28); m.Sira = U16(b, 30); m.LogAralik = (sbyte)b[33];
                if ((m.Tur == Sync || m.Tur == FollowUp || m.Tur == DelayResp) && n >= 44) { m.Saniye = U48(b, 34); m.Nano = U32(b, 40); }
                if (m.Tur == DelayResp && n >= 54) { m.IstekKimlik = Id(b, 44, 8); m.IstekPort = U16(b, 52); }
                if (m.Tur == Announce)
                {
                    if (n < 64) return null;
                    m.UtcFark = (short)U16(b, 44); m.Oncelik1 = b[47]; m.Sinif = b[48]; m.Dogruluk = b[49]; m.Varyans = U16(b, 50);
                    m.Oncelik2 = b[52]; m.GmId = Id(b, 53, 8); m.Adim = U16(b, 61); m.ZamanKaynagi = b[63]; m.GmVar = true;
                }
                return m;
            }
            if (b[0] == 0 && b[1] == 1 && n >= 40)
            {
                var m = new PtpMesaj { Surum = 1 };
                m.Altalan = Encoding.ASCII.GetString(b, 4, 16).TrimEnd('\0', ' ');
                int ctrl = b[32];
                m.Tur = ctrl == 0 ? Sync : ctrl == 1 ? DelayReq : ctrl == 2 ? FollowUp : ctrl == 3 ? DelayResp : Management;
                m.ClockId = Id(b, 22, 6); m.Port = U16(b, 28); m.Sira = U16(b, 30);
                m.IkiAdim = true; // v1 her zaman iki adımlıdır (Follow_Up)
                if ((ctrl == 0 || ctrl == 1) && n >= 84)
                {
                    m.Saniye = U32(b, 40); m.Nano = U32(b, 44);
                    m.UtcFark = (short)U16(b, 50);
                    m.GmId = Id(b, 54, 6);
                    m.V1Stratum = b[67];
                    m.V1Kimlik = Encoding.ASCII.GetString(b, 68, 4).TrimEnd('\0', ' ');
                    m.V1Tercih = b[77] != 0;
                    m.LogAralik = (sbyte)b[83];
                    m.GmVar = ctrl == 0;
                }
                if (ctrl == 2 && n >= 52) { m.Saniye = U32(b, 44); m.Nano = U32(b, 48); }
                return m;
            }
            return null;
        }

        // ---- Mesaj üretimi (master modu ve testler için) ----
        static void Yaz16(byte[] b, int i, int v) { b[i] = (byte)(v >> 8); b[i + 1] = (byte)v; }
        static void ZamanYaz(byte[] b, int i, long sn, long ns)
        {
            for (int k = 5; k >= 0; k--) { b[i + k] = (byte)sn; sn >>= 8; }
            b[i + 6] = (byte)(ns >> 24); b[i + 7] = (byte)(ns >> 16); b[i + 8] = (byte)(ns >> 8); b[i + 9] = (byte)ns;
        }

        public static byte[] Baslik(int tur, int uzunluk, int domain, bool ikiAdim, byte[] clockId, int port, int sira, int log, int bayrak2)
        {
            var b = new byte[uzunluk];
            b[0] = (byte)(tur & 0x0F); b[1] = 2; Yaz16(b, 2, uzunluk); b[4] = (byte)domain;
            b[6] = (byte)(ikiAdim ? 0x02 : 0); b[7] = (byte)bayrak2;
            Array.Copy(clockId, 0, b, 20, 8); Yaz16(b, 28, port); Yaz16(b, 30, sira);
            b[32] = (byte)(tur == Sync ? 0 : tur == DelayReq ? 1 : tur == FollowUp ? 2 : tur == DelayResp ? 3 : 5);
            b[33] = (byte)(sbyte)log;
            return b;
        }

        public static byte[] AnnounceYap(int domain, byte[] clockId, int sira, int log, int p1, int sinif, int dogruluk, int varyans, int p2, int utcFark, int kaynak)
        {
            var b = Baslik(Announce, 64, domain, false, clockId, 1, sira, log, 0x0C); // ptpTimescale + currentUtcOffsetValid
            Yaz16(b, 44, utcFark); b[47] = (byte)p1; b[48] = (byte)sinif; b[49] = (byte)dogruluk; Yaz16(b, 50, varyans);
            b[52] = (byte)p2; Array.Copy(clockId, 0, b, 53, 8); Yaz16(b, 61, 0); b[63] = (byte)kaynak;
            return b;
        }

        public static byte[] SyncYap(int domain, byte[] clockId, int sira, int log) { return Baslik(Sync, 44, domain, true, clockId, 1, sira, log, 0x08); }

        public static byte[] FollowUpYap(int domain, byte[] clockId, int sira, int log, long sn, long ns)
        {
            var b = Baslik(FollowUp, 44, domain, false, clockId, 1, sira, log, 0x08);
            ZamanYaz(b, 34, sn, ns); return b;
        }

        public static byte[] DelayRespYap(int domain, byte[] clockId, int sira, int log, long sn, long ns, byte[] istekId, int istekPort)
        {
            var b = Baslik(DelayResp, 54, domain, false, clockId, 1, sira, log, 0x08);
            ZamanYaz(b, 34, sn, ns); Array.Copy(istekId, 0, b, 44, 8); Yaz16(b, 52, istekPort); return b;
        }

        public static byte[] IdBayt(string id)
        {
            var p = id.Split(':');
            var b = new byte[p.Length];
            for (int i = 0; i < p.Length; i++) b[i] = Convert.ToByte(p[i], 16);
            return b;
        }

        // MAC → EUI-64 Clock ID (ortasına FF:FE)
        public static byte[] ClockIdMac(byte[] mac)
        {
            if (mac == null || mac.Length < 6) mac = new byte[] { 0x02, 0x00, 0x00, 0x00, 0x00, 0x01 };
            return new[] { mac[0], mac[1], mac[2], (byte)0xFF, (byte)0xFE, mac[3], mac[4], mac[5] };
        }

        // Clock ID içinden MAC (EUI-64 ise ortadaki FF:FE çıkarılır)
        public static string Mac(string clockId)
        {
            var p = clockId.Split(':');
            if (p.Length == 8 && p[3] == "FF" && p[4] == "FE") return string.Join(":", p[0], p[1], p[2], p[5], p[6], p[7]);
            if (p.Length == 6) return clockId;
            return string.Join(":", p.Take(Math.Min(6, p.Length)));
        }

        public static string DogrulukYazi(int a)
        {
            if (a < 0) return "—";
            string[] t = { "25 ns", "100 ns", "250 ns", "1 µs", "2.5 µs", "10 µs", "25 µs", "100 µs", "250 µs", "1 ms", "2.5 ms", "10 ms", "25 ms", "100 ms", "250 ms", "1 s", "10 s", "> 10 s" };
            if (a >= 0x20 && a <= 0x31) return t[a - 0x20];
            if (a >= 0x17 && a < 0x20) { string[] y = { "1 ps", "2.5 ps", "10 ps", "25 ps", "100 ps", "250 ps", "1 ns", "2.5 ns", "10 ns" }; return y[a - 0x17]; }
            if (a == 0xFE) return Dil.T("bilinmiyor", "unknown", "unbekannt");
            return "0x" + a.ToString("X2");
        }

        public static string SinifYazi(int c)
        {
            if (c < 0) return "—";
            switch (c)
            {
                case 6: return "6 · " + Dil.T("referansa kilitli", "locked to reference", "an Referenz gekoppelt");
                case 7: return "7 · " + Dil.T("holdover", "holdover", "Holdover");
                case 13: return "13 · " + Dil.T("uygulama referansı", "application reference", "Anwendungsreferenz");
                case 14: return "14 · " + Dil.T("uygulama, holdover", "application, holdover", "Anwendung, Holdover");
                case 52: case 58: case 187: case 193: return c + " · " + Dil.T("referans kaybı", "degraded", "degradiert");
                case 248: return "248 · " + Dil.T("serbest (referanssız)", "free-running (default)", "freilaufend (Standard)");
                case 255: return "255 · " + Dil.T("sadece slave", "slave-only", "nur Slave");
                default: return c.ToString();
            }
        }

        public static string KaynakYazi(int k)
        {
            switch (k)
            {
                case 0x10: return Dil.T("Atom saati", "Atomic clock", "Atomuhr");
                case 0x20: return "GNSS / GPS";
                case 0x30: return Dil.T("Radyo (DCF77 vb.)", "Terrestrial radio", "Funk (DCF77 usw.)");
                case 0x39: return Dil.T("Seri zaman kodu", "Serial time code", "Serieller Zeitcode");
                case 0x40: return "PTP";
                case 0x50: return "NTP";
                case 0x60: return Dil.T("Elle ayarlı", "Hand set", "Manuell");
                case 0x90: return Dil.T("Diğer", "Other", "Andere");
                case 0xA0: return Dil.T("Dahili osilatör", "Internal oscillator", "Interner Oszillator");
                default: return k < 0 ? "—" : "0x" + k.ToString("X2");
            }
        }

        // BMCA veri seti karşılaştırması (aynı domain): negatif = a daha iyi
        public static int Karsilastir(PtpMesaj a, PtpMesaj b)
        {
            if (a.Surum == 1 || b.Surum == 1)
            {
                // v1: tercih edilen > düşük stratum > clock id
                int t = (b.V1Tercih ? 1 : 0) - (a.V1Tercih ? 1 : 0); if (t != 0) return t;
                t = a.V1Stratum.CompareTo(b.V1Stratum); if (t != 0) return t;
                return string.CompareOrdinal(a.GmId, b.GmId);
            }
            int r = a.Oncelik1.CompareTo(b.Oncelik1); if (r != 0) return r;
            r = a.Sinif.CompareTo(b.Sinif); if (r != 0) return r;
            r = a.Dogruluk.CompareTo(b.Dogruluk); if (r != 0) return r;
            r = a.Varyans.CompareTo(b.Varyans); if (r != 0) return r;
            r = a.Oncelik2.CompareTo(b.Oncelik2); if (r != 0) return r;
            r = string.CompareOrdinal(a.GmId, b.GmId); if (r != 0) return r;
            return a.Adim.CompareTo(b.Adim);
        }
    }

    // ================= Görülen PTP saati / cihazı =================
    class PtpSaat
    {
        public string Anahtar, ClockId, Ip = "";
        public int Surum, Port, Domain = -1, SdoId;
        public string Altalan = "";
        public bool BuPc;                       // master modundaki bu bilgisayar
        public long AnnounceSay, SyncSay, FollowSay, DelayReqSay, DelayRespSay, PdelaySay, DigerSay;
        public PtpMesaj SonAnnounce;
        public DateTime IlkGorulme, SonGorulme, SonAnnounceZamani;
        public int SyncLog = int.MinValue, AnnounceLog = int.MinValue;
        public bool IkiAdim;
        public double SyncHiz, DelayHiz, AnnounceHiz;
        long oncSync, oncDelay, oncAnn;
        public double? PtpFarkSn;               // PTP (UTC'ye çevrilmiş) − PC saati, yaklaşık
        public DateTime? PtpZaman;
        public DateTime FarkZamani;              // yakl. farkın en son hesaplandığı an
        public double JitterMs = -1;            // Sync varış aralıklarının sapması (yaklaşık)
        DateTime sonSyncVaris;
        double jOrt, jKare; int jSay;

        public string AlanKisa { get { return Surum == 1 ? "v1 · " + (Altalan == "" ? "?" : Altalan) : "v2 · d" + Domain; } }
        public string Alan { get { return Surum == 1 ? "PTPv1 · " + (Altalan == "" ? "?" : Altalan) : "PTPv2 · domain " + Domain; } }
        public bool Master { get { return AnnounceSay > 0 || (Surum == 1 && SonAnnounce != null) || BuPc; } }
        public bool Istemci { get { return !Master && (DelayReqSay > 0 || PdelaySay > 0); } }

        public void SyncVaris(DateTime t)
        {
            if (sonSyncVaris != default(DateTime))
            {
                double ms = (t - sonSyncVaris).Ticks / 1e4;
                if (ms > 0 && ms < 5000)
                {
                    jSay++; double d = ms - jOrt; jOrt += d / jSay; jKare += d * (ms - jOrt);
                    if (jSay >= 5) JitterMs = Math.Sqrt(jKare / (jSay - 1));
                    if (jSay > 200) { jSay = 0; jOrt = 0; jKare = 0; }
                }
            }
            sonSyncVaris = t;
        }

        public void Hizlar(double sn)
        {
            if (sn <= 0) return;
            Func<double, double, double> yumusak = (eski, yeni) => eski <= 0 ? yeni : eski * 0.6 + yeni * 0.4;
            SyncHiz = yumusak(SyncHiz, (SyncSay - oncSync) / sn); oncSync = SyncSay;
            DelayHiz = yumusak(DelayHiz, (DelayReqSay + PdelaySay - oncDelay) / sn); oncDelay = DelayReqSay + PdelaySay;
            AnnounceHiz = yumusak(AnnounceHiz, (AnnounceSay - oncAnn) / sn); oncAnn = AnnounceSay;
        }

        // Duyuru zaman aşımı: 3 duyuru aralığı (en az 3 s; v1 için en az 6 s)
        public double ZamanAsimiSn
        {
            get
            {
                int log = Surum == 1 ? (SyncLog == int.MinValue ? 1 : SyncLog) : (AnnounceLog == int.MinValue ? 1 : AnnounceLog);
                return Math.Max(Surum == 1 ? 6 : 3, 3 * Math.Pow(2, Math.Max(-7, Math.Min(6, log))));
            }
        }

        public bool AktifMaster(DateTime simdi) { return SonAnnounce != null && (BuPc || (simdi - SonAnnounceZamani).TotalSeconds <= ZamanAsimiSn); }
    }

    // ================= Dinleyici =================
    class Izleyici
    {
        public int OlayPortu = Ptp.OlayPort, GenelPortu = Ptp.GenelPort;
        public IPAddress Kart;      // seçili kartın IPv4 adresi (null: varsayılan)
        public bool Paylas;         // Dante Controller / DVS açıkken portu paylaş
        public bool Coklu = true;   // multicast gruplarına katıl
        public readonly object Kilit = new object();
        public readonly Dictionary<string, PtpSaat> Saatler = new Dictionary<string, PtpSaat>();
        public readonly ConcurrentQueue<string> Olaylar = new ConcurrentQueue<string>();
        public long Toplam, PtpDisi;
        public Action<PtpMesaj, IPEndPoint, DateTime> DelayReqGeldi;   // master modu bağlar
        public Socket OlaySoketi { get { return s1; } }
        public Socket GenelSoketi { get { return s2; } }
        Socket s1, s2;
        volatile bool calis;

        public void Baslat()
        {
            calis = true;
            try { s1 = Ac(OlayPortu); s2 = Ac(GenelPortu); }
            catch { Durdur(); throw; }
            foreach (var s in new[] { s1, s2 })
            {
                var sk = s;
                new Thread(() => Dinle(sk)) { IsBackground = true, Name = "PTP dinle" }.Start();
            }
        }

        public void Durdur()
        {
            calis = false;
            foreach (var s in new[] { s1, s2 }) if (s != null) try { s.Close(); } catch { }
            s1 = s2 = null;
        }

        Socket Ac(int port)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            try
            {
                if (Paylas)
                {
                    s.ExclusiveAddressUse = false;
                    s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                }
                else
                {
                    try { s.ExclusiveAddressUse = true; } catch { }
                }
                s.Bind(new IPEndPoint(IPAddress.Any, port));
                if (Coklu)
                {
                    foreach (var g in Ptp.Gruplar)
                    {
                        try
                        {
                            var mo = Kart != null ? new MulticastOption(IPAddress.Parse(g), Kart) : new MulticastOption(IPAddress.Parse(g));
                            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, mo);
                        }
                        catch { }
                    }
                    try
                    {
                        if (Kart != null) s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, Kart.GetAddressBytes());
                        s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
                        s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, false);
                    }
                    catch { }
                }
                return s;
            }
            catch { s.Close(); throw; }
        }

        void Dinle(Socket s)
        {
            var buf = new byte[2048];
            while (calis)
            {
                EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                int n;
                try { n = s.ReceiveFrom(buf, ref ep); }
                catch (ObjectDisposedException) { break; }
                catch (SocketException) { if (!calis) break; continue; }
                catch { if (!calis) break; continue; }
                var t = Zaman.Simdi();
                try { Isle(buf, n, (IPEndPoint)ep, t); } catch { }
            }
        }

        void Olay(string s) { Olaylar.Enqueue(s); }

        public void Isle(byte[] b, int n, IPEndPoint kaynak, DateTime t)
        {
            var m = Ptp.Coz(b, n);
            Action<PtpMesaj, IPEndPoint, DateTime> dr = null;
            lock (Kilit)
            {
                Toplam++;
                if (m == null) { PtpDisi++; return; }
                string key = m.Surum + "|" + m.ClockId + "|" + m.Port + "|" + (m.Surum == 2 ? m.Domain.ToString() : m.Altalan);
                PtpSaat s;
                if (!Saatler.TryGetValue(key, out s))
                {
                    s = new PtpSaat { Anahtar = key, ClockId = m.ClockId, Port = m.Port, Surum = m.Surum, Domain = m.Domain, Altalan = m.Altalan, IlkGorulme = t };
                    Saatler[key] = s;
                }
                s.Ip = kaynak.Address.ToString(); s.SonGorulme = t; s.SdoId = m.SdoId;
                switch (m.Tur)
                {
                    case Ptp.Announce:
                        s.AnnounceSay++;
                        if (s.SonAnnounce == null)
                            Olay(Dil.T("Yeni master: ", "New master: ", "Neuer Master: ") + s.ClockId + " (" + s.Ip + ") · " + s.Alan + " · GM " + m.GmId + " · P1 " + m.Oncelik1 + " · class " + m.Sinif);
                        else if (s.SonAnnounce.GmId != m.GmId)
                            Olay(Dil.T("Grandmaster değişti: ", "Grandmaster changed: ", "Grandmaster gewechselt: ") + s.SonAnnounce.GmId + " → " + m.GmId + " · " + s.Alan);
                        else if (s.SonAnnounce.Sinif != m.Sinif)
                            Olay("Clock class " + s.SonAnnounce.Sinif + " → " + m.Sinif + " · " + m.GmId);
                        else if ((t - s.SonAnnounceZamani).TotalSeconds > s.ZamanAsimiSn)
                            Olay(Dil.T("Master yeniden duyuru yapıyor: ", "Master announcing again: ", "Master meldet sich wieder: ") + s.ClockId + " · " + s.Alan);
                        s.SonAnnounce = m; s.SonAnnounceZamani = t; s.AnnounceLog = m.LogAralik;
                        break;
                    case Ptp.Sync:
                        s.SyncSay++; s.SyncVaris(t);
                        if (m.Surum == 2) { s.SyncLog = m.LogAralik; s.IkiAdim = m.IkiAdim; }
                        if (m.Surum == 1 && m.GmVar)
                        {
                            s.SyncLog = m.LogAralik; s.IkiAdim = true;
                            if (s.SonAnnounce == null)
                                Olay(Dil.T("Yeni master: ", "New master: ", "Neuer Master: ") + s.ClockId + " (" + s.Ip + ") · " + s.Alan + " · GM " + m.GmId + " · stratum " + m.V1Stratum);
                            else if (s.SonAnnounce.GmId != m.GmId)
                                Olay(Dil.T("Grandmaster değişti: ", "Grandmaster changed: ", "Grandmaster gewechselt: ") + s.SonAnnounce.GmId + " → " + m.GmId + " · " + s.Alan);
                            s.SonAnnounce = m; s.SonAnnounceZamani = t;
                        }
                        if (m.Surum == 2 && !m.IkiAdim && m.Saniye >= 0) ZamanHesapla(s, m, t);
                        break;
                    case Ptp.FollowUp:
                        s.FollowSay++;
                        if (m.Saniye >= 0) ZamanHesapla(s, m, t);
                        break;
                    case Ptp.DelayReq:
                        s.DelayReqSay++;
                        dr = DelayReqGeldi;
                        break;
                    case Ptp.DelayResp: s.DelayRespSay++; break;
                    case Ptp.PdelayReq: case Ptp.PdelayResp: case Ptp.PdelayRespFU: s.PdelaySay++; break;
                    default: s.DigerSay++; break;
                }
            }
            if (dr != null) dr(m, kaynak, t);
        }

        static void ZamanHesapla(PtpSaat s, PtpMesaj m, DateTime t)
        {
            double utcFark = 0;
            if (s.Surum == 2) utcFark = (s.SonAnnounce != null && s.SonAnnounce.UtcFark != int.MinValue) ? s.SonAnnounce.UtcFark : 37;
            double ptpUtc = m.Saniye + m.Nano / 1e9 - utcFark;
            s.PtpFarkSn = ptpUtc - Zaman.Unix(t); s.FarkZamani = t;
            try { s.PtpZaman = Zaman.Epoch.AddSeconds(Math.Max(0, Math.Min(ptpUtc, 253402300799))); } catch { s.PtpZaman = null; }
        }

        public void Hizlar(double sn) { lock (Kilit) foreach (var s in Saatler.Values) s.Hizlar(sn); }

        public void Temizle() { lock (Kilit) { Saatler.Clear(); Toplam = 0; PtpDisi = 0; } }

        public List<PtpSaat> Kopya() { lock (Kilit) return Saatler.Values.ToList(); }
    }

    // ================= Değerlendirme ve uyarılar =================
    class Uyari { public int Seviye; public string Metin; }   // 0 bilgi, 1 dikkat, 2 sorun

    class AlanOzet
    {
        public string Alan;
        public PtpSaat EnIyi;
        public List<PtpSaat> Masterlar = new List<PtpSaat>();
        public int Istemci;
        public string Profil = "";
    }

    static class Degerlendirme
    {
        public static string Profil(PtpSaat s)
        {
            if (s == null) return "";
            if (s.Surum == 1) return Dil.T("PTPv1 (Dante varsayılanı)", "PTPv1 (Dante default)", "PTPv1 (Dante-Standard)");
            if (s.SdoId == 1) return "IEEE 802.1AS (gPTP)";
            if (s.Domain == 127 && s.AnnounceLog == -2) return "SMPTE ST 2059-2";
            if (s.Domain == 127) return "SMPTE ST 2059-2 (domain 127)";
            if (s.Domain == 0 && s.SyncLog != int.MinValue && s.SyncLog <= -3) return "AES67 / Dante PTPv2";
            if (s.Domain == 0) return Dil.T("IEEE 1588 varsayılan / AES67", "IEEE 1588 default / AES67", "IEEE 1588 Standard / AES67");
            return "IEEE 1588 (domain " + s.Domain + ")";
        }

        public static List<AlanOzet> Ozetler(List<PtpSaat> liste, DateTime simdi)
        {
            var r = new List<AlanOzet>();
            foreach (var g in liste.GroupBy(x => x.Alan).OrderBy(x => x.Key))
            {
                var o = new AlanOzet { Alan = g.Key };
                o.Masterlar = g.Where(x => x.AktifMaster(simdi)).ToList();
                o.Istemci = g.Count(x => x.Istemci && (simdi - x.SonGorulme).TotalSeconds < 30);
                if (o.Masterlar.Count > 0)
                {
                    var sirali = o.Masterlar.ToList();
                    sirali.Sort((a, b) => Ptp.Karsilastir(a.SonAnnounce, b.SonAnnounce));
                    o.EnIyi = sirali[0];
                }
                else o.EnIyi = g.Where(x => x.SonAnnounce != null).OrderByDescending(x => x.SonAnnounceZamani).FirstOrDefault();
                o.Profil = Profil(o.EnIyi ?? g.First());
                if (o.EnIyi != null || o.Istemci > 0) r.Add(o);
            }
            return r;
        }

        public static List<Uyari> Uyarilar(List<PtpSaat> liste, DateTime simdi, long toplam, double dinlemeSn)
        {
            var u = new List<Uyari>();
            Action<int, string> ekle = (sv, m) => u.Add(new Uyari { Seviye = sv, Metin = m });
            if (dinlemeSn >= 8 && toplam == 0)
                ekle(2, Dil.T("Hiç PTP mesajı gelmedi. Doğru ağ kartı mı seçili? Switch'te IGMP snooping varsa querier açık mı, VLAN doğru mu, güvenlik duvarı izin veriyor mu?",
                              "No PTP messages received. Is the right network card selected? If the switch uses IGMP snooping, is a querier active? Is the VLAN right, does the firewall allow it?",
                              "Keine PTP-Nachrichten empfangen. Richtige Netzwerkkarte gewählt? Bei IGMP-Snooping: ist ein Querier aktiv? Stimmt das VLAN, lässt die Firewall es zu?"));
            var ozet = Ozetler(liste, simdi);
            foreach (var o in ozet)
            {
                var gm = o.Masterlar.Select(x => x.SonAnnounce.GmId).Distinct().ToList();
                if (o.Masterlar.Count == 0 && o.EnIyi != null)
                    ekle(2, o.Alan + ": " + Dil.T("master'dan duyuru gelmiyor (son: ", "no announce from the master (last: ", "keine Announce-Nachrichten vom Master (zuletzt: ") + o.EnIyi.SonAnnounceZamani.ToLocalTime().ToString("HH:mm:ss") + ").");
                if (gm.Count > 1)
                    ekle(2, o.Alan + ": " + Dil.T("birden fazla grandmaster duyuru yapıyor: ", "more than one grandmaster is announcing: ", "mehr als ein Grandmaster meldet sich: ") + string.Join(", ", gm) +
                        Dil.T(". BMCA'ya göre kazanması gereken: ", ". According to BMCA the winner should be: ", ". Laut BMCA sollte gewinnen: ") + o.EnIyi.SonAnnounce.GmId +
                        Dil.T(". Diğeri neden pasife geçmiyor? Domain/profil ayarlarını kontrol edin.", ". Why doesn't the other go passive? Check domain/profile settings.", ". Warum wird der andere nicht passiv? Domain-/Profileinstellungen prüfen."));
                if (o.Masterlar.Count == 0 || o.EnIyi == null || o.EnIyi.SonAnnounce == null) continue;
                var a = o.EnIyi.SonAnnounce;
                if (o.EnIyi.BuPc)
                    ekle(1, o.Alan + ": " + Dil.T("Bu bilgisayar şu an grandmaster (simülatör). Canlı yayında kullanmayın.", "This computer is currently the grandmaster (simulator). Do not use in live production.", "Dieser Computer ist gerade Grandmaster (Simulator). Nicht im Live-Betrieb verwenden."));
                if (a.Surum == 2)
                {
                    if (a.Sinif == 248)
                        ekle(1, o.Alan + ": " + Dil.T("grandmaster serbest çalışıyor (class 248, referans yok). Senkron olur ama gerçek zamana bağlı değildir.", "grandmaster is free-running (class 248, no reference). Devices sync, but not to real time.", "Grandmaster läuft frei (Class 248, keine Referenz). Synchron, aber nicht an Echtzeit gebunden."));
                    else if (a.Sinif == 7 || a.Sinif == 14)
                        ekle(1, o.Alan + ": " + Dil.T("grandmaster holdover'da (referansını kaybetmiş).", "grandmaster is in holdover (lost its reference).", "Grandmaster im Holdover (Referenz verloren)."));
                    else if (a.Sinif == 52 || a.Sinif == 58 || a.Sinif == 187 || a.Sinif == 193)
                        ekle(1, o.Alan + ": " + Dil.T("grandmaster referans kaybı bildiriyor (class ", "grandmaster reports a degraded reference (class ", "Grandmaster meldet degradierte Referenz (Class ") + a.Sinif + ").");
                }
                var gmS = o.EnIyi;
                if (gmS.SyncLog != int.MinValue && gmS.SyncHiz > 0 && !gmS.BuPc)
                {
                    double beklenen = Math.Pow(2, -gmS.SyncLog);
                    if (gmS.SyncHiz < beklenen * 0.5 && (simdi - gmS.IlkGorulme).TotalSeconds > 6)
                        ekle(1, o.Alan + ": " + Dil.T("Sync mesajları beklenenden seyrek (", "Sync messages are sparser than expected (", "Sync-Nachrichten seltener als erwartet (") +
                            gmS.SyncHiz.ToString("0.#") + "/s, " + Dil.T("beklenen ", "expected ", "erwartet ") + beklenen.ToString("0.#") + "/s). " +
                            Dil.T("Paket kaybı veya IGMP sorunu olabilir.", "Possible packet loss or IGMP issue.", "Möglicher Paketverlust oder IGMP-Problem."));
                }
                if (gmS.PtpZaman.HasValue && gmS.PtpZaman.Value.Year < 2000)
                    ekle(0, o.Alan + ": " + Dil.T("PTP zamanı 1970'ten sayıyor; grandmaster gerçek saate ayarlı değil. Senkron için sorun değil, zaman damgaları için GM'i GPS/NTP'ye bağlayın.",
                                                  "PTP time counts from 1970; the grandmaster is not set to real time. Fine for sync, but connect the GM to GPS/NTP for timestamps.",
                                                  "PTP-Zeit zählt ab 1970; der Grandmaster ist nicht auf Echtzeit gestellt. Für Sync ok, für Zeitstempel GM an GPS/NTP anbinden."));
                else if (gmS.PtpFarkSn.HasValue && Math.Abs(gmS.PtpFarkSn.Value) > 1 && !gmS.BuPc)
                    ekle(0, o.Alan + ": " + Dil.T("PTP saati ile bu bilgisayarın saati arasında ", "PTP time and this computer's clock differ by ", "PTP-Zeit und Uhr dieses Computers weichen um ") +
                        FarkYazi(gmS.PtpFarkSn.Value) + Dil.T(" fark var; hangisinin yanlış olduğunu kontrol edin.", "; check which one is wrong.", " ab; prüfen, welche falsch ist."));
            }
            var domainler = liste.Where(x => x.Surum == 2 && x.Master).Select(x => x.Domain).Distinct().OrderBy(x => x).ToList();
            if (domainler.Count > 1)
                ekle(0, Dil.T("Ağda birden fazla PTPv2 domain'i var: ", "More than one PTPv2 domain on the network: ", "Mehrere PTPv2-Domains im Netz: ") + string.Join(", ", domainler) +
                    Dil.T(". Cihazların domain ayarlarını kontrol edin.", ". Check the domain settings of the devices.", ". Domain-Einstellungen der Geräte prüfen."));
            if (liste.Any(x => x.Surum == 1) && liste.Any(x => x.Surum == 2))
                ekle(0, Dil.T("Hem PTPv1 hem PTPv2 var. Dante cihazlarında AES67 modu açıksa bu normaldir.", "Both PTPv1 and PTPv2 present. Normal if AES67 mode is enabled on Dante devices.", "PTPv1 und PTPv2 vorhanden. Normal, wenn bei Dante-Geräten der AES67-Modus aktiv ist."));
            return u.OrderByDescending(x => x.Seviye).ToList();
        }

        public static string FarkYazi(double sn)
        {
            double a = Math.Abs(sn); string isaret = sn < 0 ? "−" : "+";
            if (a >= 86400) return isaret + (a / 86400).ToString("0.#") + Dil.T(" gün", " days", " Tage");
            if (a >= 60) return isaret + (a / 60).ToString("0.#") + Dil.T(" dk", " min", " min");
            if (a >= 1) return isaret + a.ToString("0.000") + " s";
            return isaret + (a * 1000).ToString("0.0") + " ms";
        }
    }

    // ================= Master (simülatör) =================
    class PtpMaster
    {
        public int Domain = 0, Oncelik1 = 250, Oncelik2 = 250, Sinif = 248, Dogruluk = 0xFE, Varyans = 0xFFFF, SyncLog = -3, AnnounceLog = 1, UtcFark = 37;
        public byte[] ClockId = Ptp.ClockIdMac(null);
        public Izleyici Iz;
        public IPAddress Hedef = IPAddress.Parse("224.0.1.129");
        public volatile bool Pasif;          // ağda daha iyi master var
        public long Gonderilen, Cevaplanan;
        public PtpSaat Kendisi;
        volatile bool calis;
        Thread th;
        int syncSira, annSira, respSira;

        public string ClockIdYazi { get { return Ptp.Id(ClockId, 0, 8); } }

        public void Baslat()
        {
            if (Iz == null || Iz.OlaySoketi == null) throw new InvalidOperationException("dinleyici yok");
            calis = true;
            Kendisi = new PtpSaat { Anahtar = "PC", ClockId = ClockIdYazi, Port = 1, Surum = 2, Domain = Domain, BuPc = true, IlkGorulme = DateTime.UtcNow, Ip = Dil.T("bu PC", "this PC", "dieser PC") };
            Kendisi.SonAnnounce = Ptp.Coz(Duyuru(), 64);
            Kendisi.SonAnnounceZamani = DateTime.UtcNow; Kendisi.AnnounceLog = AnnounceLog; Kendisi.SyncLog = SyncLog; Kendisi.IkiAdim = true;
            lock (Iz.Kilit) Iz.Saatler[Kendisi.Anahtar] = Kendisi;
            Iz.DelayReqGeldi = DelayReq;
            Zaman.Hassas(true);
            th = new Thread(Dongu) { IsBackground = true, Name = "PTP master", Priority = ThreadPriority.Highest };
            th.Start();
        }

        public void Durdur()
        {
            calis = false;
            if (Iz != null) { Iz.DelayReqGeldi = null; lock (Iz.Kilit) Iz.Saatler.Remove("PC"); }
            try { if (th != null) th.Join(500); } catch { }
            Zaman.Hassas(false);
        }

        byte[] Duyuru() { return Ptp.AnnounceYap(Domain, ClockId, annSira, AnnounceLog, Oncelik1, Sinif, Dogruluk, Varyans, Oncelik2, UtcFark, 0xA0); }

        void Gonder(Socket s, byte[] b, int port)
        {
            try { s.SendTo(b, new IPEndPoint(Hedef, port)); Interlocked.Increment(ref Gonderilen); } catch { }
        }

        static void PtpZamani(DateTime t, int utcFark, out long sn, out long ns)
        {
            long tick = (t - Zaman.Epoch).Ticks;
            sn = tick / 10000000 + utcFark; ns = (tick % 10000000) * 100;
        }

        // Ağda bu ayarlardan daha iyi bir master varsa pasif kal (BMCA)
        void PasifKontrol()
        {
            var ben = Kendisi.SonAnnounce; var simdi = Zaman.Simdi(); bool daha = false;
            lock (Iz.Kilit)
                foreach (var s in Iz.Saatler.Values)
                    if (!s.BuPc && s.Surum == 2 && s.Domain == Domain && s.SonAnnounce != null && s.AktifMaster(simdi) && Ptp.Karsilastir(s.SonAnnounce, ben) < 0) daha = true;
            Pasif = daha;
        }

        void Dongu()
        {
            var sw = Stopwatch.StartNew();
            double syncAr = Math.Pow(2, SyncLog) * 1000, annAr = Math.Pow(2, AnnounceLog) * 1000;
            double sonrakiSync = 0, sonrakiAnn = 0;
            while (calis)
            {
                double ms = sw.Elapsed.TotalMilliseconds;
                if (ms >= sonrakiAnn)
                {
                    sonrakiAnn += annAr;
                    PasifKontrol();
                    if (!Pasif) { Gonder(Iz.GenelSoketi, Duyuru(), Ptp.GenelPort); annSira = (annSira + 1) & 0xFFFF; }
                    lock (Iz.Kilit) { Kendisi.SonAnnounceZamani = Zaman.Simdi(); Kendisi.AnnounceSay++; }
                }
                if (ms >= sonrakiSync)
                {
                    sonrakiSync += syncAr;
                    if (!Pasif)
                    {
                        int sira = syncSira; syncSira = (syncSira + 1) & 0xFFFF;
                        var sync = Ptp.SyncYap(Domain, ClockId, sira, SyncLog);
                        Gonder(Iz.OlaySoketi, sync, Ptp.OlayPort);
                        var t = Zaman.Simdi();   // gönderimden hemen sonra (yazılım zaman damgası)
                        long sn, ns; PtpZamani(t, UtcFark, out sn, out ns);
                        Gonder(Iz.GenelSoketi, Ptp.FollowUpYap(Domain, ClockId, sira, SyncLog, sn, ns), Ptp.GenelPort);
                        lock (Iz.Kilit) { Kendisi.SyncSay++; Kendisi.FollowSay++; Kendisi.SonGorulme = t; }
                    }
                }
                double bekle = Math.Min(sonrakiSync, sonrakiAnn) - sw.Elapsed.TotalMilliseconds;
                if (bekle > 2) Thread.Sleep((int)Math.Min(bekle - 1, 50));
                else if (bekle > 0) Thread.SpinWait(200);
                if (sw.Elapsed.TotalMilliseconds - sonrakiSync > 2000) sonrakiSync = sw.Elapsed.TotalMilliseconds; // uyku sonrası birikmeyi önle
            }
        }

        void DelayReq(PtpMesaj m, IPEndPoint kaynak, DateTime t)
        {
            if (!calis || Pasif || m.Surum != 2 || m.Domain != Domain) return;
            long sn, ns; PtpZamani(t, UtcFark, out sn, out ns);
            var b = Ptp.DelayRespYap(Domain, ClockId, m.Sira, SyncLog, sn, ns, Ptp.IdBayt(m.ClockId), m.Port);
            Gonder(Iz.GenelSoketi, b, Ptp.GenelPort);
            Interlocked.Increment(ref Cevaplanan);
        }
    }

    // ================= Port sahibi (netstat) =================
    static class PortBilgi
    {
        // "UDP    0.0.0.0:319    *:*    4321" satırlarından PID'leri çıkarır
        public static List<int> PidBul(string netstat, int port)
        {
            var r = new List<int>();
            foreach (var ham in (netstat ?? "").Replace("\r", "").Split('\n'))
            {
                var p = ham.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 4 || !p[0].Equals("UDP", StringComparison.OrdinalIgnoreCase)) continue;
                int i = p[1].LastIndexOf(':');
                int pt, pid;
                if (i > 0 && int.TryParse(p[1].Substring(i + 1), out pt) && pt == port && int.TryParse(p[p.Length - 1], out pid) && !r.Contains(pid)) r.Add(pid);
            }
            return r;
        }

        public static string Sahipler(int port)
        {
            try
            {
                var sb = new StringBuilder();
                Ag.Calistir("netstat", "-ano -p UDP", sb);
                var adlar = new List<string>();
                foreach (var pid in PidBul(sb.ToString(), port))
                {
                    if (pid == Process.GetCurrentProcess().Id) continue;
                    try { adlar.Add(Process.GetProcessById(pid).ProcessName + " (PID " + pid + ")"); } catch { adlar.Add("PID " + pid); }
                }
                return string.Join(", ", adlar);
            }
            catch { return ""; }
        }
    }

    static class Ag
    {
        public static int Calistir(string exe, string args, StringBuilder sb)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(30000);
                    if (sb != null) sb.AppendLine(o.Trim());
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { if (sb != null) sb.AppendLine(ex.Message); return -1; }
        }
    }

    static class CihazBilgi
    {
        static Dictionary<string, string> oui;
        static readonly object kilit = new object();

        public static string Uretici(string mac)
        {
            if (string.IsNullOrEmpty(mac) || mac.Length < 8) return "";
            lock (kilit)
            {
                if (oui == null)
                {
                    oui = new Dictionary<string, string>();
                    try
                    {
                        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("oui.gz"))
                        using (var g = new GZipStream(s, CompressionMode.Decompress))
                        using (var r = new StreamReader(g, Encoding.UTF8))
                        {
                            string l;
                            while ((l = r.ReadLine()) != null)
                            {
                                int i = l.IndexOf('\t');
                                if (i == 6) oui[l.Substring(0, 6)] = l.Substring(7);
                            }
                        }
                    }
                    catch { }
                }
            }
            string k = mac.Replace(":", "").Replace("-", "").ToUpperInvariant();
            if (k.Length < 6) return "";
            string v;
            return oui.TryGetValue(k.Substring(0, 6), out v) ? v : "";
        }
    }


    // ================= Kayıt (uzun süreli izleme) =================
    // Seçilen süre boyunca olayları, uyarıları ve belli aralıklarla grandmaster özetini kaydeder.
    // Metin log canlı yazılır (program kapanırsa da kalır); Excel dosyası kayıt bitince yazılır.
    // Seçilen (BMCA'ya göre en iyi) grandmaster'ın alan başına takibi: değişince önceki ve sonraki yaklaşık farkla bildirir
    class GmTakip
    {
        class Durum { public string Gm, Fark, EskiGm, EskiFark; public DateTime Ilk, Degisti; public bool Bekliyor; }
        public class Degisim { public string Alan, Metin; }
        readonly Dictionary<string, Durum> alanlar = new Dictionary<string, Durum>();

        public void Temizle() { alanlar.Clear(); }

        // "min"den eski bir hesap yeni grandmaster'ın farkı sayılmaz
        static string Fark(PtpSaat s, DateTime min)
        {
            if (!s.PtpFarkSn.HasValue || s.BuPc || s.FarkZamani < min) return null;
            return s.PtpZaman.HasValue && s.PtpZaman.Value.Year < 2000 ? "1970" : Degerlendirme.FarkYazi(s.PtpFarkSn.Value);
        }

        static Degisim Yaz(string alan, Durum d, string sonra)
        {
            d.Bekliyor = false;
            return new Degisim { Alan = alan, Metin = Dil.T("Seçilen grandmaster değişti: ", "Selected grandmaster changed: ", "Gewählter Grandmaster gewechselt: ") + d.EskiGm + " → " + d.Gm + " · " + alan +
                Dil.T(" · fark: önce ", " · offset: before ", " · Abw.: vorher ") + (d.EskiFark ?? "—") + Dil.T(" / sonra ", " / after ", " / nachher ") + (sonra ?? "—") };
        }

        public List<Degisim> Bak(List<AlanOzet> ozet, DateTime t)
        {
            var r = new List<Degisim>();
            foreach (var o in ozet)
            {
                // Master yokken son seçilen hatırlanır; yerine başkası gelince değişim sayılır
                if (o.Masterlar.Count == 0 || o.EnIyi == null || o.EnIyi.SonAnnounce == null) continue;
                string gm = o.EnIyi.SonAnnounce.GmId;
                Durum d;
                if (!alanlar.TryGetValue(o.Alan, out d)) { alanlar[o.Alan] = new Durum { Gm = gm, Ilk = t, Fark = Fark(o.EnIyi, DateTime.MinValue) }; continue; }
                if (gm != d.Gm)
                {
                    if (d.Bekliyor) r.Add(Yaz(o.Alan, d, null));
                    // İlk saniyelerde master'lar sırayla duyulur; bu bir değişim değildir
                    if ((t - d.Ilk).TotalSeconds >= 3) { d.EskiGm = d.Gm; d.EskiFark = d.Fark; d.Degisti = t; d.Bekliyor = true; }
                    d.Gm = gm; d.Fark = null;
                }
                var f = Fark(o.EnIyi, d.Bekliyor ? d.Degisti.AddSeconds(-2) : DateTime.MinValue);
                if (f != null) d.Fark = f;
                // Yeni grandmaster'ın farkı henüz hesaplanmadıysa en çok 3 saniye beklenir
                if (d.Bekliyor && (f != null || (t - d.Degisti).TotalSeconds >= 3)) r.Add(Yaz(o.Alan, d, f));
            }
            return r;
        }
    }

    class Kayitci
    {
        public DateTime Baslangic;           // yerel saat
        public TimeSpan? Sure;               // null: durdurana kadar
        public int AralikSn = 10;
        public bool Excel = true, Metin = true;
        public string Klasor, KartBilgi = "";
        public string LogYolu, ExcelYolu;
        public readonly List<string[]> Olaylar = new List<string[]>();     // zaman, tür, seviye, metin
        public readonly List<string[]> Ornekler = new List<string[]>();    // örnek satırları
        public readonly List<int> OrnekStil = new List<int>();
        public int UyariSayisi, SorunSayisi;
        StreamWriter log;
        DateTime sonOrnek = DateTime.MinValue;
        readonly HashSet<string> gmDegisen = new HashSet<string>();
        public void GmDegisti(string alan) { gmDegisen.Add(alan); }   // sonraki Tik, aralığı beklemeden satır ekler
        readonly Dictionary<string, Uyari> aktif = new Dictionary<string, Uyari>();
        readonly Dictionary<string, AlanIstatistik> istat = new Dictionary<string, AlanIstatistik>();

        class AlanIstatistik
        {
            public string Alan, Profil = "";
            public HashSet<string> Gm = new HashSet<string>();
            public int Saniye, MastersizSn, CakismaSn, SyncSay;
            public double SyncTop, SyncMin = double.MaxValue, SyncMax, JitterMax = -1, FarkMin = double.MaxValue, FarkMax = double.MinValue;
            public int IstemciMax;
        }

        public static string SureYazi(TimeSpan t) { return t.TotalHours >= 1 ? ((int)t.TotalHours) + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00") : t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00"); }

        public TimeSpan Gecen(DateTime simdi) { return simdi - Baslangic; }
        public bool Bitti(DateTime simdi) { return Sure.HasValue && simdi - Baslangic >= Sure.Value; }

        public void Baslat(DateTime simdi)
        {
            Baslangic = simdi;
            Directory.CreateDirectory(Klasor);
            string ad = "PTP_" + Dil.T("kayit", "log", "Protokoll") + "_" + simdi.ToString("yyyy-MM-dd_HHmmss");
            LogYolu = Metin ? Path.Combine(Klasor, ad + ".log") : null;
            ExcelYolu = Excel ? Path.Combine(Klasor, ad + ".xlsx") : null;
            if (Metin)
            {
                log = new StreamWriter(LogYolu, false, new UTF8Encoding(true)) { AutoFlush = true, NewLine = "\r\n" };
                log.WriteLine(AnaForm.Baslik + " v" + Assembly.GetExecutingAssembly().GetName().Version.ToString(2) + " · " + Dil.T("Kayıt", "Log", "Protokoll"));
                log.WriteLine(Dil.T("Başlangıç: ", "Start: ", "Beginn: ") + simdi.ToString("yyyy-MM-dd HH:mm:ss") + "   ·   " + Dil.T("Süre: ", "Duration: ", "Dauer: ") + SureMetni + "   ·   " + Dil.T("Özet aralığı: ", "Summary interval: ", "Übersichtsintervall: ") + AralikSn + " s");
                log.WriteLine(Dil.T("Bilgisayar: ", "Computer: ", "Computer: ") + Environment.MachineName + "   ·   " + KartBilgi);
                log.WriteLine(new string('-', 100));
            }
        }

        public string SureMetni { get { return Sure.HasValue ? SureYazi(Sure.Value) : Dil.T("durdurana kadar", "until stopped", "bis zum Stopp"); } }

        void Yaz(DateTime t, string tur, string metin)
        {
            if (log == null) return;
            try { log.WriteLine(t.ToString("yyyy-MM-dd HH:mm:ss") + "  " + tur.PadRight(10) + "  " + metin); } catch { }
        }

        public void Olay(DateTime t, string metin)
        {
            Olaylar.Add(new[] { t.ToString("yyyy-MM-dd HH:mm:ss"), Dil.T("Olay", "Event", "Ereignis"), "", metin });
            Yaz(t, Dil.T("OLAY", "EVENT", "EREIGNIS"), metin);
        }

        // Uyarının kimliği: içindeki sayılar çıkarılır (hız, saat gibi değerler değişse de aynı uyarı sayılır)
        public static string UyariAnahtari(Uyari u) { return u.Seviye + "|" + Regex.Replace(u.Metin, @"[\d.,:]+", "#"); }

        static string SeviyeYazi(int s) { return s == 2 ? Dil.T("Sorun", "Problem", "Problem") : s == 1 ? Dil.T("Dikkat", "Warning", "Achtung") : Dil.T("Bilgi", "Info", "Info"); }

        // Saniyede bir: uyarı başlangıç / bitişleri, istatistik, aralıklı özet
        public void Tik(DateTime t, List<AlanOzet> ozet, List<Uyari> uyarilar, long toplam, int cihaz)
        {
            var simdiki = new Dictionary<string, Uyari>();
            foreach (var u in uyarilar) simdiki[UyariAnahtari(u)] = u;
            foreach (var kv in simdiki)
                if (!aktif.ContainsKey(kv.Key))
                {
                    if (kv.Value.Seviye == 2) SorunSayisi++; else if (kv.Value.Seviye == 1) UyariSayisi++;
                    Olaylar.Add(new[] { t.ToString("yyyy-MM-dd HH:mm:ss"), Dil.T("Uyarı başladı", "Warning started", "Warnung begann"), SeviyeYazi(kv.Value.Seviye), kv.Value.Metin });
                    Yaz(t, SeviyeYazi(kv.Value.Seviye).ToUpper(Dil.Kultur), kv.Value.Metin);
                }
            foreach (var kv in aktif)
                if (!simdiki.ContainsKey(kv.Key))
                {
                    Olaylar.Add(new[] { t.ToString("yyyy-MM-dd HH:mm:ss"), Dil.T("Uyarı bitti", "Warning cleared", "Warnung beendet"), SeviyeYazi(kv.Value.Seviye), kv.Value.Metin });
                    Yaz(t, Dil.T("BİTTİ", "CLEARED", "BEENDET"), kv.Value.Metin);
                }
            aktif.Clear();
            foreach (var kv in simdiki) aktif[kv.Key] = kv.Value;

            foreach (var o in ozet)
            {
                AlanIstatistik a;
                if (!istat.TryGetValue(o.Alan, out a)) istat[o.Alan] = a = new AlanIstatistik { Alan = o.Alan };
                a.Saniye++; a.Profil = o.Profil;
                a.IstemciMax = Math.Max(a.IstemciMax, o.Istemci);
                if (o.Masterlar.Count == 0) { a.MastersizSn++; continue; }
                foreach (var m in o.Masterlar) a.Gm.Add(m.SonAnnounce.GmId);
                if (o.Masterlar.Select(x => x.SonAnnounce.GmId).Distinct().Count() > 1) a.CakismaSn++;
                var e = o.EnIyi;
                if (e.SyncHiz > 0) { a.SyncTop += e.SyncHiz; a.SyncSay++; a.SyncMin = Math.Min(a.SyncMin, e.SyncHiz); a.SyncMax = Math.Max(a.SyncMax, e.SyncHiz); }
                if (e.JitterMs >= 0) a.JitterMax = Math.Max(a.JitterMax, e.JitterMs);
                if (e.PtpFarkSn.HasValue && !(e.PtpZaman.HasValue && e.PtpZaman.Value.Year < 2000)) { a.FarkMin = Math.Min(a.FarkMin, e.PtpFarkSn.Value); a.FarkMax = Math.Max(a.FarkMax, e.PtpFarkSn.Value); }
            }

            bool aralik = sonOrnek == DateTime.MinValue || (t - sonOrnek).TotalSeconds >= AralikSn - 0.05;
            if (!aralik && gmDegisen.Count == 0) return;
            if (aralik) sonOrnek = t;
            int enKotu = uyarilar.Count == 0 ? -1 : uyarilar.Max(x => x.Seviye);
            string durum = enKotu == 2 ? Dil.T("Sorun", "Problem", "Problem") : enKotu == 1 ? Dil.T("Dikkat", "Warning", "Achtung") : "OK";
            if (ozet.Count == 0)
            {
                gmDegisen.Clear();
                Ornekler.Add(new[] { t.ToString("yyyy-MM-dd HH:mm:ss"), "—", "", "", "", "", "", "", "", "", "", "", "0", "0", toplam.ToString(), durum });
                OrnekStil.Add(enKotu == 2 ? 3 : 0);
                Yaz(t, Dil.T("ÖZET", "SUMMARY", "ÜBERSICHT"), Dil.T("PTP yok", "No PTP", "Kein PTP") + " · " + toplam + Dil.T(" mesaj", " messages", " Nachrichten"));
                return;
            }
            foreach (var o in ozet)
            {
                bool degisti = gmDegisen.Contains(o.Alan);
                if (!aralik && !degisti) continue;
                var e = o.EnIyi; var a = e == null ? null : e.SonAnnounce;
                bool master = o.Masterlar.Count > 0;
                string fark = e != null && e.PtpFarkSn.HasValue ? (e.PtpZaman.HasValue && e.PtpZaman.Value.Year < 2000 ? "1970" : Degerlendirme.FarkYazi(e.PtpFarkSn.Value)) : "";
                var satir = new[]
                {
                    t.ToString("yyyy-MM-dd HH:mm:ss"), o.Alan, o.Profil,
                    a != null ? a.GmId : "", e != null ? e.Ip : "",
                    a != null && a.Surum == 2 ? a.Oncelik1 + "/" + a.Oncelik2 : a != null ? "st " + a.V1Stratum : "",
                    a != null && a.Surum == 2 ? a.Sinif.ToString() : "",
                    a != null && a.Surum == 2 ? Ptp.DogrulukYazi(a.Dogruluk) : "",
                    e != null && e.SyncHiz > 0 ? e.SyncHiz.ToString("0.0") : "",
                    e != null && e.Surum == 2 && e.AnnounceHiz > 0 ? e.AnnounceHiz.ToString("0.0") : "",
                    fark, e != null && e.JitterMs >= 0 ? e.JitterMs.ToString("0.00") : "",
                    o.Masterlar.Count.ToString(), o.Istemci.ToString(), toplam.ToString(),
                    !master ? Dil.T("Master yok", "No master", "Kein Master") : o.Masterlar.Select(x => x.SonAnnounce.GmId).Distinct().Count() > 1 ? Dil.T("Çakışma", "Conflict", "Konflikt") : durum
                };
                int stil = !master || satir[15] == Dil.T("Çakışma", "Conflict", "Konflikt") ? 3 : enKotu == 1 ? 7 : 0;
                if (degisti)
                {
                    satir[15] = Dil.T("GM değişti", "GM changed", "GM gewechselt") + (satir[15] == "OK" ? "" : " · " + satir[15]);
                    stil = 6;   // mavi satır
                }
                Ornekler.Add(satir);
                OrnekStil.Add(stil);
                Yaz(t, Dil.T("ÖZET", "SUMMARY", "ÜBERSICHT"), o.Alan + " · GM " + satir[3] + " (" + satir[4] + ") · P1/P2 " + satir[5] + " · class " + (satir[6] == "" ? "—" : satir[6]) + " · Sync " + (satir[8] == "" ? "—" : satir[8] + "/s") + " · " +
                    Dil.T("fark ", "offset ", "Abw. ") + (fark == "" ? "—" : fark) + " · jitter " + (satir[11] == "" ? "—" : satir[11] + " ms") + " · " + o.Masterlar.Count + " master · " + o.Istemci + Dil.T(" istemci", " clients", " Clients") + " · " + satir[15]);
            }
            gmDegisen.Clear();
        }

        // Kaydı kapatır, Excel'i yazar; oluşan dosyaları döndürür
        public List<string> Bitir(DateTime t, List<PtpSaat> liste, long toplam, string neden)
        {
            var dosyalar = new List<string>();
            var gecen = t - Baslangic;
            if (log != null)
            {
                try
                {
                    log.WriteLine(new string('-', 100));
                    log.WriteLine(Dil.T("Bitiş: ", "End: ", "Ende: ") + t.ToString("yyyy-MM-dd HH:mm:ss") + "   ·   " + Dil.T("Geçen süre: ", "Elapsed: ", "Dauer: ") + SureYazi(gecen) + "   ·   " + neden);
                    log.WriteLine(Dil.T("Toplam mesaj: ", "Total messages: ", "Nachrichten gesamt: ") + toplam + "   ·   " + Dil.T("Sorun: ", "Problems: ", "Probleme: ") + SorunSayisi + "   ·   " + Dil.T("Dikkat: ", "Warnings: ", "Warnungen: ") + UyariSayisi);
                    foreach (var a in istat.Values) log.WriteLine("  " + IstatYazi(a));
                    log.Dispose();
                }
                catch { }
                log = null;
                dosyalar.Add(LogYolu);
            }
            if (Excel)
            {
                try { ExcelYaz(t, liste, toplam, neden); dosyalar.Add(ExcelYolu); }
                catch (Exception ex) { dosyalar.Add("Excel: " + ex.Message); }
            }
            return dosyalar;
        }

        string IstatYazi(AlanIstatistik a)
        {
            return a.Alan + " · GM: " + (a.Gm.Count == 0 ? "—" : string.Join(", ", a.Gm)) + " · " + Dil.T("master yok: ", "no master: ", "kein Master: ") + a.MastersizSn + " s · " + Dil.T("çakışma: ", "conflict: ", "Konflikt: ") + a.CakismaSn + " s · Sync/s " +
                   (a.SyncSay > 0 ? a.SyncMin.ToString("0.0") + " / " + (a.SyncTop / a.SyncSay).ToString("0.0") + " / " + a.SyncMax.ToString("0.0") : "—") + " · jitter max " + (a.JitterMax >= 0 ? a.JitterMax.ToString("0.00") + " ms" : "—");
        }

        void ExcelYaz(DateTime t, List<PtpSaat> liste, long toplam, string neden)
        {
            string surum = Assembly.GetExecutingAssembly().GetName().Version.ToString(2);
            // Özet
            var oz = new ExcelSayfa { Ad = Dil.T("Özet", "Summary", "Übersicht"), Genislik = new double[] { 26, 30, 16, 16, 14, 14, 22, 14, 12 }, BaslikSatiri = 0 };
            oz.Ekle(1, AnaForm.Baslik + " v" + surum + " · " + Dil.T("Kayıt", "Log", "Protokoll"));
            oz.Ekle(0);
            oz.Ekle(5, Dil.T("Başlangıç", "Start", "Beginn"), Baslangic.ToString("yyyy-MM-dd HH:mm:ss"));
            oz.Ekle(5, Dil.T("Bitiş", "End", "Ende"), t.ToString("yyyy-MM-dd HH:mm:ss"));
            oz.Ekle(5, Dil.T("Geçen süre", "Elapsed", "Dauer"), SureYazi(t - Baslangic) + "  (" + Dil.T("seçilen: ", "chosen: ", "gewählt: ") + SureMetni + ")");
            oz.Ekle(5, Dil.T("Bitiş nedeni", "Ended by", "Beendet durch"), neden);
            oz.Ekle(5, Dil.T("Bilgisayar / kart", "Computer / card", "Computer / Karte"), Environment.MachineName + "  ·  " + KartBilgi);
            oz.Ekle(5, Dil.T("Toplam mesaj", "Total messages", "Nachrichten gesamt"), toplam.ToString("N0", Dil.Kultur));
            oz.Ekle(5, Dil.T("Görülen PTP cihazı", "PTP devices seen", "Gesehene PTP-Geräte"), liste.Count.ToString());
            oz.Ekle(SorunSayisi > 0 ? 3 : 4, Dil.T("Sorun uyarısı", "Problem warnings", "Problemwarnungen"), SorunSayisi.ToString());
            oz.Ekle(UyariSayisi > 0 ? 7 : 4, Dil.T("Dikkat uyarısı", "Warnings", "Warnungen"), UyariSayisi.ToString());
            oz.Ekle(0);
            oz.Ekle(2, Dil.T("Alan", "Domain", "Domain"), Dil.T("Profil", "Profile", "Profil"), Dil.T("Görülen GM", "GMs seen", "Gesehene GMs"), Dil.T("Master yok (s)", "No master (s)", "Kein Master (s)"), Dil.T("Çakışma (s)", "Conflict (s)", "Konflikt (s)"),
                   "Sync/s min / ort / max", Dil.T("Jitter max (ms)", "Jitter max (ms)", "Jitter max (ms)"), Dil.T("Fark min / max", "Offset min / max", "Abw. min / max"), Dil.T("İstemci max", "Clients max", "Clients max"));
            foreach (var a in istat.Values.OrderBy(x => x.Alan))
                oz.Ekle(a.MastersizSn > 0 || a.CakismaSn > 0 || a.Gm.Count > 1 ? 3 : 4, a.Alan, a.Profil, string.Join(", ", a.Gm), a.MastersizSn.ToString(), a.CakismaSn.ToString(),
                    a.SyncSay > 0 ? a.SyncMin.ToString("0.0") + " / " + (a.SyncTop / a.SyncSay).ToString("0.0") + " / " + a.SyncMax.ToString("0.0") : "—",
                    a.JitterMax >= 0 ? a.JitterMax.ToString("0.00") : "—",
                    a.FarkMin <= a.FarkMax ? Degerlendirme.FarkYazi(a.FarkMin) + " / " + Degerlendirme.FarkYazi(a.FarkMax) : "—", a.IstemciMax.ToString());

            // Zaman çizelgesi
            var zc = new ExcelSayfa { Ad = Dil.T("Zaman çizelgesi", "Timeline", "Zeitverlauf"), Genislik = new double[] { 20, 20, 24, 26, 15, 9, 7, 10, 8, 8, 11, 10, 8, 9, 12, 12 } };
            zc.Ekle(1, AnaForm.Baslik + " · " + Dil.T("Her ", "Every ", "Alle ") + AralikSn + " s");
            zc.Ekle(2, Dil.T("Zaman", "Time", "Zeit"), Dil.T("Alan", "Domain", "Domain"), Dil.T("Profil", "Profile", "Profil"), "Grandmaster", "IP", "P1/P2", "Class", Dil.T("Doğruluk", "Accuracy", "Genauigk."), "Sync/s", "Ann./s",
                   Dil.T("Yakl. fark", "≈ Offset", "Ca. Abw."), "Jitter (ms)", "Master", Dil.T("İstemci", "Clients", "Clients"), Dil.T("Mesaj", "Messages", "Nachrichten"), Dil.T("Durum", "Status", "Status"));
            for (int i = 0; i < Ornekler.Count; i++) { zc.Satirlar.Add(Ornekler[i]); zc.Stiller.Add(Enumerable.Repeat(OrnekStil[i], Ornekler[i].Length).ToArray()); }

            // Olaylar ve uyarılar
            var ol = new ExcelSayfa { Ad = Dil.T("Olaylar", "Events", "Ereignisse"), Genislik = new double[] { 20, 18, 10, 120 } };
            ol.Ekle(1, AnaForm.Baslik + " · " + Dil.T("Olaylar ve uyarılar", "Events and warnings", "Ereignisse und Warnungen"));
            ol.Ekle(2, Dil.T("Zaman", "Time", "Zeit"), Dil.T("Tür", "Type", "Art"), Dil.T("Seviye", "Level", "Stufe"), Dil.T("Açıklama", "Description", "Beschreibung"));
            foreach (var o in Olaylar)
                ol.Ekle(o[2] == Dil.T("Sorun", "Problem", "Problem") && o[1] != Dil.T("Uyarı bitti", "Warning cleared", "Warnung beendet") ? 3 : o[2] == Dil.T("Dikkat", "Warning", "Achtung") && o[1] != Dil.T("Uyarı bitti", "Warning cleared", "Warnung beendet") ? 7 : o[1] == Dil.T("Uyarı bitti", "Warning cleared", "Warnung beendet") ? 4 : 0, o);

            // Cihazlar (kayıt sonundaki durum)
            var ch = new ExcelSayfa { Ad = Dil.T("Cihazlar", "Devices", "Geräte"), Genislik = new double[] { 10, 20, 15, 26, 22, 9, 7, 10, 20, 20, 12, 12, 12 } };
            ch.Ekle(1, AnaForm.Baslik + " · " + Dil.T("Kayıt boyunca görülen PTP cihazları", "PTP devices seen during the log", "Während der Aufzeichnung gesehene PTP-Geräte"));
            ch.Ekle(2, Dil.T("Rol", "Role", "Rolle"), Dil.T("Alan", "Domain", "Domain"), "IP", "Clock ID", Dil.T("Üretici", "Manufacturer", "Hersteller"), "P1/P2", "Class", Dil.T("Doğruluk", "Accuracy", "Genauigk."),
                   Dil.T("İlk görülme", "First seen", "Zuerst gesehen"), Dil.T("Son görülme", "Last seen", "Zuletzt gesehen"), "Announce", "Sync", "Delay_Req");
            foreach (var s in liste.OrderBy(x => x.Master ? 0 : x.Istemci ? 1 : 2).ThenBy(x => x.Alan).ThenBy(x => x.Ip))
            {
                var a = s.SonAnnounce;
                ch.Ekle(s.Master ? 6 : 0, s.BuPc ? Dil.T("Bu PC", "This PC", "Dieser PC") : s.Master ? "Master" : s.Istemci ? Dil.T("İstemci", "Client", "Client") : "?", s.Alan, s.Ip, s.ClockId, CihazBilgi.Uretici(Ptp.Mac(s.ClockId)),
                    a != null && a.Surum == 2 ? a.Oncelik1 + "/" + a.Oncelik2 : a != null ? "st " + a.V1Stratum : "", a != null && a.Surum == 2 ? a.Sinif.ToString() : "", a != null && a.Surum == 2 ? Ptp.DogrulukYazi(a.Dogruluk) : "",
                    s.IlkGorulme.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), s.SonGorulme.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), s.AnnounceSay.ToString(), s.SyncSay.ToString(), (s.DelayReqSay + s.PdelaySay).ToString());
            }
            Technoscope.Excel.XlsxYaz(ExcelYolu, new List<ExcelSayfa> { oz, zc, ol, ch });
        }
    }

    class KayitForm : Form
    {
        public static readonly int[] Sureler = { 5, 10, 15, 30, 60, 120, 240, 480, 720, 1440, 0 };   // dakika; 0: durdurana kadar
        public static readonly int[] Araliklar = { 1, 5, 10, 30, 60 };
        public readonly ComboBox cmbSure, cmbAralik;
        public readonly CheckBox chkExcel, chkMetin, chkAc;
        public readonly TextBox txtKlasor;

        public static string SureAdi(int dk)
        {
            if (dk == 0) return Dil.T("Ben durdurana kadar", "Until I stop it", "Bis ich stoppe");
            if (dk < 60) return dk + Dil.T(" dakika", " minutes", " Minuten");
            return (dk / 60) + Dil.T(" saat", dk == 60 ? " hour" : " hours", dk == 60 ? " Stunde" : " Stunden");
        }

        public static string VarsayilanKlasor { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Technoscope", Dil.T("PTP Kayıtları", "PTP Logs", "PTP-Protokolle")); } }

        public KayitForm(int sure, int aralik, bool excel, bool metin, bool ac, string klasor, bool dinliyor)
        {
            Text = Dil.T("Kayıt", "Log", "Protokoll") + " · " + AnaForm.Baslik;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96f, 96f);
            ClientSize = new Size(560, 318);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Controls.Add(new Label
            {
                Location = new Point(16, 12), Size = new Size(528, 40), ForeColor = Color.FromArgb(60, 70, 85),
                Text = Dil.T("Seçilen süre boyunca olaylar, uyarılar ve grandmaster özeti kaydedilir. Süre dolunca kayıt biter, dinleme devam eder.",
                             "Events, warnings and a grandmaster summary are recorded for the chosen time. When it ends, the log stops; listening continues.",
                             "Ereignisse, Warnungen und eine Grandmaster-Übersicht werden für die gewählte Zeit aufgezeichnet. Danach endet das Protokoll; das Mithören läuft weiter.")
            });
            int y = 62;
            Controls.Add(new Label { Text = Dil.T("Süre", "Duration", "Dauer"), Location = new Point(16, y + 3), AutoSize = true });
            cmbSure = new ComboBox { Location = new Point(190, y), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var d in Sureler) cmbSure.Items.Add(SureAdi(d));
            cmbSure.SelectedIndex = Math.Max(0, Array.IndexOf(Sureler, sure));
            Controls.Add(cmbSure);
            y += 34;
            Controls.Add(new Label { Text = Dil.T("Özet aralığı", "Summary interval", "Übersichtsintervall"), Location = new Point(16, y + 3), AutoSize = true });
            cmbAralik = new ComboBox { Location = new Point(190, y), Size = new Size(200, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var a in Araliklar) cmbAralik.Items.Add(a < 60 ? Dil.T("her ", "every ", "alle ") + a + Dil.T(" saniye", " seconds", " Sekunden").TrimEnd() : Dil.T("her dakika", "every minute", "jede Minute"));
            cmbAralik.SelectedIndex = Math.Max(0, Array.IndexOf(Araliklar, aralik));
            Controls.Add(cmbAralik);
            y += 34;
            Controls.Add(new Label { Text = Dil.T("Dosya", "File", "Datei"), Location = new Point(16, y + 3), AutoSize = true });
            chkExcel = new CheckBox { Text = Dil.T("Excel (.xlsx) · kayıt bitince", "Excel (.xlsx) · when the log ends", "Excel (.xlsx) · am Ende"), Location = new Point(190, y + 1), AutoSize = true, Checked = excel };
            chkMetin = new CheckBox { Text = Dil.T("Metin (.log) · canlı yazılır", "Text (.log) · written live", "Text (.log) · laufend geschrieben"), Location = new Point(190, y + 25), AutoSize = true, Checked = metin };
            Controls.Add(chkExcel); Controls.Add(chkMetin);
            y += 58;
            Controls.Add(new Label { Text = Dil.T("Klasör", "Folder", "Ordner"), Location = new Point(16, y + 3), AutoSize = true });
            txtKlasor = new TextBox { Location = new Point(190, y), Size = new Size(260, 26), Text = string.IsNullOrEmpty(klasor) ? VarsayilanKlasor : klasor };
            var btnSec = new Button { Text = Dil.T("Seç…", "Browse…", "Wählen…"), Location = new Point(456, y - 1), Size = new Size(88, 28), FlatStyle = FlatStyle.System };
            btnSec.Click += (o, e) =>
            {
                using (var d = new FolderBrowserDialog { SelectedPath = txtKlasor.Text })
                    if (d.ShowDialog(this) == DialogResult.OK) txtKlasor.Text = d.SelectedPath;
            };
            Controls.Add(txtKlasor); Controls.Add(btnSec);
            y += 34;
            chkAc = new CheckBox { Text = Dil.T("Bitince klasörü aç", "Open the folder when finished", "Ordner nach Abschluss öffnen"), Location = new Point(190, y), AutoSize = true, Checked = ac };
            Controls.Add(chkAc);
            var btnTamam = new Button
            {
                Text = dinliyor ? Dil.T("● Kaydı başlat", "● Start log", "● Protokoll starten") : Dil.T("● Dinle ve kaydet", "● Listen and log", "● Mithören und protokollieren"),
                Location = new Point(286, 274), Size = new Size(160, 32), FlatStyle = FlatStyle.Flat, BackColor = Tema.Mavi, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.5f), Tag = "sabit"
            };
            btnTamam.FlatAppearance.BorderSize = 0;
            var btnIptal = new Button { Text = Dil.T("İptal", "Cancel", "Abbrechen"), Location = new Point(454, 274), Size = new Size(90, 32), FlatStyle = FlatStyle.System, DialogResult = DialogResult.Cancel };
            btnTamam.Click += (o, e) =>
            {
                if (!chkExcel.Checked && !chkMetin.Checked) { MessageBox.Show(this, Dil.T("En az bir dosya türü seçin.", "Choose at least one file type.", "Mindestens einen Dateityp wählen."), Text); return; }
                try { Directory.CreateDirectory(txtKlasor.Text.Trim()); }
                catch (Exception ex) { MessageBox.Show(this, Dil.T("Klasör oluşturulamadı:\n", "Could not create the folder:\n", "Ordner konnte nicht angelegt werden:\n") + ex.Message, Text); return; }
                DialogResult = DialogResult.OK;
            };
            Controls.Add(btnTamam); Controls.Add(btnIptal);
            CancelButton = btnIptal;
        }

        protected override void OnLoad(EventArgs e) { Tema.Uygula(this); base.OnLoad(e); }

        public int Sure { get { return Sureler[cmbSure.SelectedIndex]; } }
        public int Aralik { get { return Araliklar[cmbAralik.SelectedIndex]; } }
    }


    static class Kilavuz
    {
        public static string Md(string kod)
        {
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("kilavuz-" + kod + ".md");
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
            catch { return null; }
        }

        static string Esc(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }

        static string Satir(string s)
        {
            s = Esc(s);
            s = Regex.Replace(s, @"`([^`]+)`", "<code>$1</code>");
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "<b>$1</b>");
            s = Regex.Replace(s, @"\[([^\]]+)\]\(([^)\s]+)\)", "<a href=\"$2\">$1</a>");
            return s;
        }

        // Kılavuzda kullanılan kadar Markdown: başlık {#id}, paragraf, liste, tablo, kod, alıntı. Resimler programda gösterilmez.
        public static string Html(string md)
        {
            var sb = new StringBuilder();
            var para = new List<string>(); string liste = null; List<string[]> tablo = null; bool kod = false;
            Action kapat = () =>
            {
                if (para.Count > 0) { sb.Append("<p>").Append(string.Join(" ", para)).Append("</p>\n"); para.Clear(); }
                if (liste != null) { sb.Append("</").Append(liste).Append(">\n"); liste = null; }
                if (tablo != null)
                {
                    sb.Append("<table>");
                    for (int i = 0; i < tablo.Count; i++)
                    {
                        sb.Append("<tr>");
                        foreach (var c in tablo[i]) sb.Append(i == 0 ? "<th>" : "<td>").Append(Satir(c)).Append(i == 0 ? "</th>" : "</td>");
                        sb.Append("</tr>");
                    }
                    sb.Append("</table>\n"); tablo = null;
                }
            };
            foreach (var ham in (md ?? "").Replace("\r", "").Split('\n'))
            {
                if (kod) { if (ham.StartsWith("```")) { sb.Append("</pre>\n"); kod = false; } else sb.Append(Esc(ham)).Append("\n"); continue; }
                if (ham.StartsWith("```")) { kapat(); sb.Append("<pre>"); kod = true; continue; }
                string t = ham.Trim();
                if (t == "") { kapat(); continue; }
                var m = Regex.Match(t, @"^(#{1,3})\s+(.*?)(?:\s+\{#([\w-]+)\})?$");
                if (m.Success)
                {
                    kapat(); int n = m.Groups[1].Length;
                    sb.Append("<h").Append(n).Append(m.Groups[3].Success ? " id=\"" + m.Groups[3].Value + "\"" : "").Append(">").Append(Satir(m.Groups[2].Value)).Append("</h").Append(n).Append(">\n");
                    continue;
                }
                if (t.StartsWith("|"))
                {
                    if (tablo == null) { kapat(); tablo = new List<string[]>(); }
                    var h = t.Trim('|').Split('|').Select(x => x.Trim()).ToArray();
                    if (!h.All(x => Regex.IsMatch(x, @"^:?-+:?$"))) tablo.Add(h);
                    continue;
                }
                if (Regex.IsMatch(t, @"^!\[[^\]]*\]\([^)]+\)$")) { kapat(); continue; }
                m = Regex.Match(t, @"^([-*]|\d+\.)\s+(.*)$");
                if (m.Success)
                {
                    string tur = char.IsDigit(m.Groups[1].Value[0]) ? "ol" : "ul";
                    if (liste != tur) { kapat(); sb.Append("<").Append(tur).Append(">\n"); liste = tur; }
                    sb.Append("<li>").Append(Satir(m.Groups[2].Value)).Append("</li>\n");
                    continue;
                }
                if (t.StartsWith(">")) { kapat(); sb.Append("<blockquote>").Append(Satir(t.TrimStart('>').Trim())).Append("</blockquote>\n"); continue; }
                if (liste != null || tablo != null) kapat();
                para.Add(Satir(t));
            }
            kapat();
            if (kod) sb.Append("</pre>\n");
            return sb.ToString();
        }

        public static string Sayfa(string md, bool koyu)
        {
            string z = koyu ? "#1c1e22" : "#f4f7fb", y = koyu ? "#26292e" : "#ffffff", m = koyu ? "#e4e8ee" : "#283241", k = koyu ? "#4e545e" : "#c8cdd4", a = koyu ? "#9fd0ff" : "#1565c0", kz = koyu ? "#16181c" : "#eef2f7";
            return "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\"><style>" +
                "body{margin:0;background:" + z + ";color:" + m + ";font:15px/1.55 'Segoe UI',sans-serif}" +
                ".s{max-width:760px;margin:0 auto;padding:18px 26px 40px;background:" + y + ";min-height:100%}" +
                "h1{font:600 24px 'Segoe UI Semibold','Segoe UI',sans-serif;margin:6px 0 4px;color:#1e90ff}" +
                "h2{font:600 19px 'Segoe UI Semibold','Segoe UI',sans-serif;margin:28px 0 8px;padding-top:12px;border-top:1px solid " + k + "}" +
                "h3{font:600 16px 'Segoe UI Semibold','Segoe UI',sans-serif;margin:18px 0 6px}" +
                "a{color:" + a + "}code{font:13px Consolas,monospace;background:" + kz + ";padding:1px 4px;border-radius:3px}" +
                "pre{font:13px/1.45 Consolas,monospace;background:" + kz + ";border:1px solid " + k + ";padding:10px 12px;overflow:auto}" +
                "table{border-collapse:collapse;width:100%;margin:8px 0}th,td{border:1px solid " + k + ";padding:6px 8px;text-align:left;vertical-align:top}th{background:" + kz + "}" +
                "blockquote{margin:12px 0;padding:8px 12px;border-left:4px solid #1e90ff;background:" + kz + "}li{margin:3px 0}" +
                "</style></head><body><div class=\"s\">" + Html(md) + "</div></body></html>";
        }
    }

    class KilavuzForm : Form
    {
        static KilavuzForm acik;
        readonly WebBrowser wb;
        string bekleyen;

        public static void Goster(string bolum)
        {
            if (acik == null || acik.IsDisposed) { acik = new KilavuzForm(); acik.Show(); }
            else { if (acik.WindowState == FormWindowState.Minimized) acik.WindowState = FormWindowState.Normal; acik.Activate(); }
            acik.Git(bolum);
        }

        KilavuzForm()
        {
            Text = Dil.T("Kılavuz", "Manual", "Handbuch") + " · " + AnaForm.Baslik;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(860, Math.Min(820, Screen.PrimaryScreen.WorkingArea.Height - 40));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            wb = new WebBrowser { Dock = DockStyle.Fill, IsWebBrowserContextMenuEnabled = false, AllowWebBrowserDrop = false, ScriptErrorsSuppressed = true };
            wb.Navigating += (o, e) =>
            {
                string u = e.Url.ToString();
                if (u.StartsWith("http") || u.StartsWith("mailto:")) { e.Cancel = true; AnaForm.Ac(u); }
            };
            wb.DocumentCompleted += (o, e) => { if (bekleyen != null) { Kaydir(bekleyen); bekleyen = null; } };
            Controls.Add(wb);
            Tema.Uygula(this);
            string md = Kilavuz.Md(Dil.Kodlar[Dil.K]) ?? Kilavuz.Md("tr") ?? "# " + AnaForm.Baslik;
            wb.DocumentText = Kilavuz.Sayfa(md, Tema.Koyu);
        }

        void Git(string b)
        {
            if (string.IsNullOrEmpty(b)) return;
            if (wb.ReadyState == WebBrowserReadyState.Complete && wb.Document != null) Kaydir(b); else bekleyen = b;
        }

        void Kaydir(string b) { try { var el = wb.Document.GetElementById(b); if (el != null) el.ScrollIntoView(true); } catch { } }
    }


    // ================= Güncelleme (soran) =================
    // Açılışta GitHub'daki son sürüme bir kez bakar. Yeni sürüm varsa başlıkta sarı bir bağlantı gösterir.
    // Asla kendiliğinden kurmaz: kullanıcı "Güncelle"ye basıp onaylarsa zip'i indirir, yeni exe'yi aynı klasöre koyar,
    // yeni programı açar ve eski exe'yi sildirir. Ayarlar (%APPDATA%) olduğu gibi kalır.
    // Program yönetici izni istediği için Windows'un "Run" kaydı yetmez: en yüksek yetkili bir zamanlanmış görev kurulur.
    // Böylece her açılışta izin sorusu çıkmaz.
    static class WindowsBaslat
    {
        internal static string Ad = "PTP Monitor";
        public const string Arg = "--acilis";   // programı Windows'un açtığını belli eder

        static int Calistir(string arg, out string cikti)
        {
            var p = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"), arg)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var s = Process.Start(p))
            {
                var hata = new StringBuilder();
                s.ErrorDataReceived += (o, e) => { if (e.Data != null) hata.AppendLine(e.Data); };
                s.BeginErrorReadLine();
                cikti = s.StandardOutput.ReadToEnd();
                s.WaitForExit();
                if (s.ExitCode != 0) cikti = hata.ToString().Trim();
                return s.ExitCode;
            }
        }

        static string Kacis(string m) { return System.Security.SecurityElement.Escape(m); }

        // schtasks'ın komut satırı varsayılanları pilde başlatmaz ve 3 gün sonra kapatır; bu yüzden XML ile kurulur
        internal static string Xml(string exe, string kullanici)
        {
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + Kacis(kullanici) + "</UserId></LogonTrigger></Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + Kacis(kullanici) + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + Kacis(exe) + "</Command><Arguments>" + Arg + "</Arguments></Exec></Actions></Task>";
        }

        static string Kayitli() { string c; return Calistir("/Query /TN \"" + Ad + "\" /XML", out c) == 0 ? c : null; }
        public static bool Acik { get { try { return Kayitli() != null; } catch { return false; } } }

        public static void Ayarla(bool ac)
        {
            string c;
            if (!ac)
            {
                if (Acik && Calistir("/Delete /TN \"" + Ad + "\" /F", out c) != 0) throw new Exception(c);
                return;
            }
            string dosya = Path.GetTempFileName();
            try
            {
                File.WriteAllText(dosya, Xml(Application.ExecutablePath, WindowsIdentity.GetCurrent().Name), Encoding.Unicode);
                if (Calistir("/Create /TN \"" + Ad + "\" /XML \"" + dosya + "\" /F", out c) != 0) throw new Exception(c);
            }
            finally { try { File.Delete(dosya); } catch { } }
        }

        // Güncelleme exe'nin adını değiştirir: görev eski ya da artık olmayan dosyayı gösteriyorsa bu exe'ye çevrilir
        public static void Duzelt(string eski)
        {
            try
            {
                var x = Kayitli(); if (x == null) return;
                var m = Regex.Match(x, "<Command>(.*?)</Command>");
                if (!m.Success) return;
                var yol = WebUtility.HtmlDecode(m.Groups[1].Value).Trim('"');
                if (!File.Exists(yol) || string.Equals(yol, eski, StringComparison.OrdinalIgnoreCase)) Ayarla(true);
            }
            catch { }
        }
    }

    static class Guncelleme
    {
        const string Repo = "Technoscope-Tv/ptp-monitor";
        static readonly object kilit = new object();
        static bool soruldu, indiriliyor;
        static string yeniSurum, zipAdres, sayfaAdres;
        static Action bulundu;

        static bool TestModu()
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a == "--selftest" || a == "--ekran") return true;
            return false;
        }

        // Yeni sürüm açılınca eskisini siler (eski program kapanana kadar birkaç saniye dener)
        public static void EskiyiSil()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--eskisini-sil");
            if (i < 0 || i + 1 >= args.Length) return;
            string eski = args[i + 1];
            if (string.Equals(Path.GetFullPath(eski), Path.GetFullPath(Application.ExecutablePath), StringComparison.OrdinalIgnoreCase)) return;
            new Thread(() =>
            {
                KisayollariDuzelt(eski, Application.ExecutablePath);
                KisayoluAdlandir();
                WindowsBaslat.Duzelt(eski);
                for (int k = 0; k < 60; k++)
                {
                    try { if (!File.Exists(eski)) return; File.Delete(eski); return; }
                    catch { Thread.Sleep(500); }
                }
            }) { IsBackground = true }.Start();
        }

        // Güncellemeden sonra masaüstündeki kısayollar yeni exe'yi göstersin.
        // Hedefi eski exe olan ya da aynı klasörde artık olmayan eski bir sürümü gösteren kısayollar çevrilir.
        internal static void KisayollariDuzelt(string eski, string yeni, string yalniz = null)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return;
                string yeniTam = Path.GetFullPath(yeni), eskiTam = Path.GetFullPath(eski), klasor = Path.GetDirectoryName(yeniTam);
                Func<string, string> kok = ad => Regex.Replace(Path.GetFileNameWithoutExtension(ad), @"_v\d+(\.\d+)*(_yeni)?$", "", RegexOptions.IgnoreCase);
                string urun = kok(yeniTam);
                Func<string, bool> eskiMi = h =>
                {
                    if (string.IsNullOrEmpty(h)) return false;
                    string tam = Path.GetFullPath(h);
                    if (string.Equals(tam, yeniTam, StringComparison.OrdinalIgnoreCase)) return false;
                    if (string.Equals(tam, eskiTam, StringComparison.OrdinalIgnoreCase)) return true;
                    return string.Equals(Path.GetDirectoryName(tam), klasor, StringComparison.OrdinalIgnoreCase)
                        && tam.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && urun != "" && string.Equals(kok(tam), urun, StringComparison.OrdinalIgnoreCase) && !File.Exists(tam);
                };
                object kabuk = Activator.CreateInstance(t);
                try
                {
                    foreach (var d in yalniz != null ? new[] { yalniz } : new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) })
                    {
                        if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                        foreach (var dosya in Directory.GetFiles(d, "*.lnk"))
                        {
                            object k = null;
                            try
                            {
                                k = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, kabuk, new object[] { dosya });
                                var kt = k.GetType();
                                string hedef = kt.InvokeMember("TargetPath", BindingFlags.GetProperty, null, k, null) as string;
                                if (!eskiMi(hedef)) continue;
                                kt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, k, new object[] { yeniTam });
                                kt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, k, new object[] { klasor });
                                string ikon = kt.InvokeMember("IconLocation", BindingFlags.GetProperty, null, k, null) as string ?? "";
                                int virgul = ikon.LastIndexOf(',');
                                string ikonDosya = virgul >= 0 ? ikon.Substring(0, virgul) : ikon;
                                if (ikonDosya.Trim() == "" || eskiMi(ikonDosya.Trim()))
                                    kt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, k, new object[] { yeniTam + ",0" });
                                kt.InvokeMember("Save", BindingFlags.InvokeMethod, null, k, null);
                            }
                            catch { }   // ortak masaüstü yönetici izni ister; olmazsa geç
                            finally { if (k != null) try { Marshal.ReleaseComObject(k); } catch { } }
                        }
                    }
                }
                finally { try { Marshal.ReleaseComObject(kabuk); } catch { } }
            }
            catch { }
        }

        // Masaüstü kısayolu; varsa yeni exe'ye çevrilir (ikincisi açılmaz).
        internal const string KisayolAdi = "PTP Monitor", EskiKisayolAdi = "Technoscope PTP Monitor";

        // Eski adlı kısayol yeni ada çevrilir; ikisi birden kalmaz
        internal static void KisayoluAdlandir(string klasor = null)
        {
            try
            {
                string d = klasor ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string eski = Path.Combine(d, EskiKisayolAdi + ".lnk"), yeni = Path.Combine(d, KisayolAdi + ".lnk");
                if (!File.Exists(eski)) return;
                if (File.Exists(yeni)) File.Delete(eski); else File.Move(eski, yeni);
            }
            catch { }
        }
        public static string MasaustuKisayolu(string klasor = null)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) throw new Exception("WScript.Shell");
            string exe = Path.GetFullPath(Application.ExecutablePath);
            KisayoluAdlandir(klasor);
            string yol = Path.Combine(klasor ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), KisayolAdi + ".lnk");
            object kabuk = Activator.CreateInstance(t), k = null;
            try
            {
                k = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, kabuk, new object[] { yol });
                var kt = k.GetType();
                kt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, k, new object[] { exe });
                kt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, k, new object[] { Path.GetDirectoryName(exe) });
                kt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, k, new object[] { exe + ",0" });
                kt.InvokeMember("Description", BindingFlags.SetProperty, null, k, new object[] { KisayolAdi });
                kt.InvokeMember("Save", BindingFlags.InvokeMethod, null, k, null);
            }
            finally
            {
                if (k != null) try { Marshal.ReleaseComObject(k); } catch { }
                try { Marshal.ReleaseComObject(kabuk); } catch { }
            }
            return yol;
        }

        // Başlıktaki "by Kamil Özgen · Technoscope" yazısının yerine bağlantıyı koyar
        public static void Bagla(Form f, Label by, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            if (TestModu() || by.Parent == null) return;
            var lnk = new LinkLabel
            {
                AutoSize = true, Location = by.Location, BackColor = by.BackColor, Font = new Font(by.Font, FontStyle.Bold),
                LinkColor = Color.FromArgb(255, 204, 51), ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Visible = false
            };
            by.Parent.Controls.Add(lnk);
            lnk.BringToFront();
            Action goster = () =>
            {
                if (lnk.IsDisposed || yeniSurum == null) return;
                lnk.Text = string.Format(Dil.T("Yeni sürüm v{0} hazır · Güncelle", "New version v{0} available · Update", "Neue Version v{0} verfügbar · Aktualisieren"), yeniSurum);
                lnk.Visible = true;
                by.Visible = false;
            };
            lnk.LinkClicked += (o, e) => Tikla(f, lnk, mesgul, baslik, mesgulYazi);
            if (yeniSurum != null) { goster(); return; }
            Action bul = () =>
            {
                try
                {
                    if (f.IsDisposed) return;
                    if (f.IsHandleCreated) f.BeginInvoke(goster);
                    else f.HandleCreated += (o, e) => f.BeginInvoke(goster);
                }
                catch { }
            };
            lock (kilit) bulundu += bul;
            f.FormClosed += (o, e) => { lock (kilit) bulundu -= bul; };
            if (soruldu) return;
            soruldu = true;
            new Thread(Sor) { IsBackground = true }.Start();
        }

        static HttpWebRequest Istek(string adres, int sure)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var r = (HttpWebRequest)WebRequest.Create(adres);
            r.UserAgent = "Technoscope-Tools";
            r.Timeout = sure;
            r.ReadWriteTimeout = sure;
            return r;
        }

        // true: yeni sürüm var; false: güncel; GitHub'a ulaşılamazsa hata fırlatır
        static bool Bak()
        {
            var r = Istek("https://api.github.com/repos/" + Repo + "/releases/latest", 8000);
            r.Accept = "application/vnd.github+json";
            string j;
            using (var y = r.GetResponse())
            using (var s = new StreamReader(y.GetResponseStream(), Encoding.UTF8)) j = s.ReadToEnd();
            var m = Regex.Match(j, "\"tag_name\"\\s*:\\s*\"v?(\\d+)\\.(\\d+)");
            if (!m.Success) throw new Exception("tag_name");
            int maj = int.Parse(m.Groups[1].Value), min = int.Parse(m.Groups[2].Value);
            var bu = Assembly.GetExecutingAssembly().GetName().Version;
            if (maj < bu.Major || (maj == bu.Major && min <= bu.Minor)) return false;
            var z = Regex.Match(j, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"");
            var h = Regex.Match(j, "\"html_url\"\\s*:\\s*\"([^\"]+/releases/tag/[^\"]+)\"");
            zipAdres = z.Success ? z.Groups[1].Value : null;
            sayfaAdres = h.Success ? h.Groups[1].Value : "https://github.com/" + Repo + "/releases/latest";
            yeniSurum = maj + "." + min;
            return true;
        }

        static void Sor()
        {
            try
            {
                if (!Bak()) return;
                Action a;
                lock (kilit) a = bulundu;
                if (a != null) a();
            }
            catch { } // İnternet yoksa sessizce geç
        }

        // Başlıktaki "Güncellemeleri denetle" bağlantısı: hemen bakar ve sonucu her durumda söyler.
        public static void Denetle(Form f, Control lnk, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            if (indiriliyor || TestModu()) return;
            string yazi = lnk.Text;
            lnk.Enabled = false;
            lnk.Text = Dil.T("Denetleniyor…", "Checking…", "Wird geprüft…");
            new Thread(() =>
            {
                bool yeni = false, yok = false; string hata = null;
                try { yeni = Bak(); }
                catch (WebException ex) { var y = ex.Response as HttpWebResponse; yok = y != null && y.StatusCode == HttpStatusCode.NotFound; hata = ex.Message; }
                catch (Exception ex) { hata = ex.Message; }
                try
                {
                    f.BeginInvoke((Action)(() =>
                    {
                        if (lnk.IsDisposed) return;
                        lnk.Text = yazi; lnk.Enabled = true;
                        if (yok) MessageBox.Show(f, Dil.T("GitHub'da henüz yayınlanmış sürüm yok.", "No version has been published on GitHub yet.", "Auf GitHub ist noch keine Version veröffentlicht."), baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else if (hata != null) MessageBox.Show(f, Dil.T("Güncelleme denetlenemedi:\n", "Could not check for updates:\n", "Die Update-Prüfung ist fehlgeschlagen:\n") + hata, baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        else if (!yeni) MessageBox.Show(f, Dil.T("Güncel sürümdesiniz: v", "You have the latest version: v", "Sie haben die neueste Version: v") + Assembly.GetExecutingAssembly().GetName().Version.ToString(2), baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        else
                        {
                            Action a; lock (kilit) a = bulundu;
                            if (a != null) a(); // sarı bağlantı da görünsün
                            Tikla(f, lnk, mesgul, baslik, mesgulYazi);
                        }
                    }));
                }
                catch { }
            }) { IsBackground = true }.Start();
        }

        static void SayfayiAc()
        {
            try { Process.Start(new ProcessStartInfo(sayfaAdres ?? "https://github.com/" + Repo + "/releases/latest") { UseShellExecute = true }); } catch { }
        }

        static bool Yazilabilir(string klasor)
        {
            try
            {
                string t = Path.Combine(klasor, ".technoscope-yazma-testi");
                File.WriteAllText(t, "x");
                File.Delete(t);
                return true;
            }
            catch { return false; }
        }

        static void Tikla(Form f, Control lnk, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            if (indiriliyor) return;
            if (mesgul != null && mesgul()) { MessageBox.Show(f, mesgulYazi, baslik, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string exe = Application.ExecutablePath, klasor = Path.GetDirectoryName(exe);
            if (zipAdres == null || !Yazilabilir(klasor))
            {
                MessageBox.Show(f, Dil.T("Program bu klasöre yeni sürümü yazamıyor. Sürüm sayfası tarayıcıda açılacak; yeni zip dosyasını oradan indirin.",
                                         "The program cannot write the new version to this folder. The release page will open in your browser; download the new zip there.",
                                         "Das Programm kann die neue Version nicht in diesen Ordner schreiben. Die Release-Seite wird im Browser geöffnet; dort die neue Zip-Datei herunterladen."),
                    baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                SayfayiAc();
                return;
            }
            if (MessageBox.Show(f, string.Format(Dil.T("{0} v{1} indirilip bu klasöre konsun mu?\n\nProgram kapanır, yeni sürüm açılır ve eski exe silinir. Ayarlarınız korunur.",
                                                       "Download {0} v{1} into this folder?\n\nThe program closes, the new version opens and the old exe is deleted. Your settings are kept.",
                                                       "{0} v{1} herunterladen und in diesen Ordner legen?\n\nDas Programm schließt sich, die neue Version startet und die alte exe wird gelöscht. Ihre Einstellungen bleiben erhalten."), baslik, yeniSurum),
                    baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            indiriliyor = true;
            string eskiYazi = lnk.Text;
            lnk.Text = Dil.T("Yeni sürüm indiriliyor…", "Downloading new version…", "Neue Version wird geladen…");
            lnk.Enabled = false;
            new Thread(() =>
            {
                string yeniExe = null, hata = null;
                try
                {
                    var ms = new MemoryStream();
                    using (var y = Istek(zipAdres, 30000).GetResponse())
                    using (var s = y.GetResponseStream()) s.CopyTo(ms);
                    ms.Position = 0;
                    using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
                    {
                        var g = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
                        if (g == null) throw new Exception(Dil.T("Zip dosyasında program bulunamadı.", "No program found in the zip file.", "Kein Programm in der Zip-Datei gefunden."));
                        string hedef = Path.Combine(klasor, g.Name);
                        if (string.Equals(hedef, exe, StringComparison.OrdinalIgnoreCase))
                            hedef = Path.Combine(klasor, Path.GetFileNameWithoutExtension(g.Name) + "_yeni.exe");
                        string gecici = hedef + ".indiriliyor";
                        using (var es = g.Open())
                        using (var fs = File.Create(gecici)) es.CopyTo(fs);
                        if (File.Exists(hedef)) File.Delete(hedef);
                        File.Move(gecici, hedef);
                        yeniExe = hedef;
                    }
                }
                catch (Exception ex) { hata = ex.Message; }
                try { f.BeginInvoke((Action)(() => Bitti(f, lnk, eskiYazi, yeniExe, hata, exe, mesgul, baslik, mesgulYazi))); } catch { }
            }) { IsBackground = true }.Start();
        }

        static void Bitti(Form f, Control lnk, string eskiYazi, string yeniExe, string hata, string exe, Func<bool> mesgul, string baslik, string mesgulYazi)
        {
            indiriliyor = false;
            if (!lnk.IsDisposed) { lnk.Text = eskiYazi; lnk.Enabled = true; }
            if (yeniExe == null)
            {
                if (MessageBox.Show(f, Dil.T("Yeni sürüm indirilemedi:\n", "The new version could not be downloaded:\n", "Die neue Version konnte nicht geladen werden:\n") + hata +
                        Dil.T("\n\nSürüm sayfası tarayıcıda açılsın mı?", "\n\nOpen the release page in the browser?", "\n\nRelease-Seite im Browser öffnen?"),
                        baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) SayfayiAc();
                return;
            }
            if (mesgul != null && mesgul())
            {
                MessageBox.Show(f, mesgulYazi + "\n\n" + Dil.T("Yeni sürüm indirildi: ", "The new version was downloaded: ", "Die neue Version wurde geladen: ") + yeniExe,
                    baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Process.Start(new ProcessStartInfo(yeniExe, "--eskisini-sil \"" + exe + "\"") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(yeniExe) }); }
            catch (Exception ex)
            {
                MessageBox.Show(f, Dil.T("Yeni sürüm açılamadı:\n", "The new version could not be started:\n", "Die neue Version konnte nicht gestartet werden:\n") + ex.Message + "\n\n" + yeniExe,
                    baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Application.Exit();
        }
    }

    static class Program
    {
        public static bool Yeniden;
        public static Point? SonKonum;
        public static bool Acilista;   // Windows açılışında saatin yanında başlanacak
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return KendiniSina(args.Length > 1 ? args[1] : "selftest.txt");
            if (args.Length > 0 && args[0] == "--ekran") return EkranGoruntusu(args);
            if (args.Length == 0 && AnaForm.OneCagir()) return 0;
            Dil.Yukle(AnaForm.AyarDosyasi);
            if (!IsAdmin())
            {
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true, Verb = "runas" }); }
                catch
                {
                    MessageBox.Show(Dil.T("Bu program PTP portları (UDP 319/320) için güvenlik duvarı izni ister; bunun için yönetici izni gerekir.\n\nLütfen açılan pencerede \"Evet\"e tıklayın.",
                                          "This program needs a firewall rule for the PTP ports (UDP 319/320), which requires administrator rights.\n\nPlease click \"Yes\" in the window that opens.",
                                          "Dieses Programm benötigt eine Firewall-Regel für die PTP-Ports (UDP 319/320) und dafür Administratorrechte.\n\nBitte im folgenden Fenster auf \"Ja\" klicken."),
                        AnaForm.Baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return 0;
            }
            try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Tema.Yukle(AnaForm.AyarDosyasi);
            if (!AnaForm.IlkKopya(args)) return 0;
            Acilista = args.Contains(WindowsBaslat.Arg) && AnaForm.AcilisTepsiOku();
            Guncelleme.KisayoluAdlandir();
            Guncelleme.EskiyiSil();
            do { Yeniden = false; Application.Run(new AnaForm()); } while (Yeniden);
            return 0;
        }

        static bool IsAdmin()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        static byte[] Hex(string s)
        {
            s = s.Replace(" ", "");
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }

        // Derleme sırasında çalışan otomatik test
        static int KendiniSina(string dosya)
        {
            var sb = new StringBuilder(); bool ok = true;
            Action<bool, string> kontrol = (sart, ad) => { sb.AppendLine((sart ? "OK   " : "HATA ") + ad); if (!sart) ok = false; };
            try
            {
                var gm1 = Hex("001DC1FFFE123456");
                var ann = Ptp.AnnounceYap(127, gm1, 7, -2, 128, 6, 0x21, 0x4E5D, 127, 37, 0x20);
                var m = Ptp.Coz(ann, ann.Length);
                kontrol(m != null && m.Surum == 2 && m.Tur == Ptp.Announce, "v2 Announce çözülür");
                kontrol(m != null && m.Domain == 127 && m.LogAralik == -2 && m.Sira == 7, "Domain / aralık / sıra");
                kontrol(m != null && m.Oncelik1 == 128 && m.Oncelik2 == 127 && m.Sinif == 6 && m.Dogruluk == 0x21 && m.Varyans == 0x4E5D, "Priority / class / accuracy / variance");
                kontrol(m != null && m.GmId == "00:1D:C1:FF:FE:12:34:56" && m.UtcFark == 37 && m.ZamanKaynagi == 0x20, "GM kimliği / UTC farkı / kaynak");
                kontrol(Ptp.Mac("00:1D:C1:FF:FE:12:34:56") == "00:1D:C1:12:34:56", "EUI-64 → MAC");
                kontrol(Ptp.DogrulukYazi(0x21) == "100 ns" && Ptp.DogrulukYazi(0x29) == "1 ms", "Doğruluk yazısı");

                var sync = Ptp.SyncYap(127, gm1, 99, -3);
                var ms = Ptp.Coz(sync, sync.Length);
                kontrol(ms != null && ms.Tur == Ptp.Sync && ms.IkiAdim && ms.LogAralik == -3 && ms.Sira == 99, "v2 Sync iki adımlı");
                var fu = Ptp.FollowUpYap(127, gm1, 99, -3, 1795000037L, 123456789L);
                var mf = Ptp.Coz(fu, fu.Length);
                kontrol(mf != null && mf.Tur == Ptp.FollowUp && mf.Saniye == 1795000037L && mf.Nano == 123456789L, "Follow_Up zaman damgası");
                var dr = Ptp.DelayRespYap(0, gm1, 5, -3, 10, 20, Hex("0011223344556677"), 3);
                var md = Ptp.Coz(dr, dr.Length);
                kontrol(md != null && md.Tur == Ptp.DelayResp && md.IstekKimlik == "00:11:22:33:44:55:66:77" && md.IstekPort == 3, "Delay_Resp istek kimliği");

                // PTPv1 (Dante) Sync
                var v1 = new byte[124];
                v1[1] = 1; v1[3] = 1; Encoding.ASCII.GetBytes("_DFLT").CopyTo(v1, 4); v1[20] = 1;
                Hex("001DC1AABBCC").CopyTo(v1, 22); v1[29] = 1; v1[31] = 42; v1[32] = 0;
                Hex("001DC1AABBCC").CopyTo(v1, 54); v1[67] = 4; Encoding.ASCII.GetBytes("DFLT").CopyTo(v1, 68); v1[77] = 1; v1[83] = 0;
                var m1 = Ptp.Coz(v1, v1.Length);
                kontrol(m1 != null && m1.Surum == 1 && m1.Tur == Ptp.Sync && m1.Altalan == "_DFLT" && m1.GmVar, "v1 Sync çözülür");
                kontrol(m1 != null && m1.ClockId == "00:1D:C1:AA:BB:CC" && m1.V1Stratum == 4 && m1.V1Kimlik == "DFLT" && m1.V1Tercih && m1.Sira == 42, "v1 GM bilgisi");
                kontrol(Ptp.Coz(new byte[60], 60) == null, "PTP olmayan paket reddedilir");

                // BMCA
                var a = Ptp.Coz(Ptp.AnnounceYap(0, gm1, 1, 1, 128, 6, 0x21, 100, 128, 37, 0x20), 64);
                var b = Ptp.Coz(Ptp.AnnounceYap(0, Hex("0000000000000001"), 1, 1, 129, 6, 0x21, 100, 128, 37, 0x20), 64);
                var c = Ptp.Coz(Ptp.AnnounceYap(0, Hex("0000000000000001"), 1, 1, 128, 248, 0xFE, 0xFFFF, 128, 37, 0xA0), 64);
                var d = Ptp.Coz(Ptp.AnnounceYap(0, Hex("0000000000000001"), 1, 1, 128, 6, 0x21, 100, 128, 37, 0x20), 64);
                kontrol(Ptp.Karsilastir(a, b) < 0, "BMCA: düşük priority1 kazanır");
                kontrol(Ptp.Karsilastir(a, c) < 0, "BMCA: düşük clock class kazanır");
                kontrol(Ptp.Karsilastir(d, a) < 0, "BMCA: eşitlikte küçük clock id kazanır");

                // Dinleyici: iki grandmaster çakışması, istemci sayısı, profil
                var iz = new Izleyici();
                var ep1 = new IPEndPoint(IPAddress.Parse("10.0.0.1"), 320);
                var ep2 = new IPEndPoint(IPAddress.Parse("10.0.0.2"), 320);
                var ep3 = new IPEndPoint(IPAddress.Parse("10.0.0.50"), 319);
                var t0 = Zaman.Simdi();
                iz.Isle(ann, ann.Length, ep1, t0);
                iz.Isle(sync, sync.Length, ep1, t0);
                var istek = Ptp.Baslik(Ptp.DelayReq, 44, 127, false, Hex("AABBCCFFFEDDEEFF"), 1, 1, 0x7F, 0);
                iz.Isle(istek, istek.Length, ep3, t0);
                var oz = Degerlendirme.Ozetler(iz.Kopya(), t0);
                kontrol(oz.Count == 1 && oz[0].EnIyi != null && oz[0].EnIyi.ClockId == "00:1D:C1:FF:FE:12:34:56" && oz[0].Istemci == 1, "Özet: en iyi master ve istemci");
                kontrol(oz.Count == 1 && oz[0].Profil == "SMPTE ST 2059-2", "Profil: ST 2059-2");
                var u1 = Degerlendirme.Uyarilar(iz.Kopya(), t0, iz.Toplam, 10);
                kontrol(!u1.Any(x => x.Seviye == 2), "Tek GM: sorun uyarısı yok");
                var ann2 = Ptp.AnnounceYap(127, Hex("0050C2FFFE000001"), 1, -2, 100, 6, 0x21, 100, 128, 37, 0x20);
                iz.Isle(ann2, ann2.Length, ep2, t0);
                var u2 = Degerlendirme.Uyarilar(iz.Kopya(), t0, iz.Toplam, 10);
                kontrol(u2.Any(x => x.Seviye == 2 && x.Metin.Contains("00:50:C2:FF:FE:00:00:01")), "İki GM: çakışma uyarısı");
                kontrol(Degerlendirme.Ozetler(iz.Kopya(), t0)[0].EnIyi.ClockId == "00:50:C2:FF:FE:00:00:01", "İki GM: BMCA kazananı (P1 100)");
                kontrol(Degerlendirme.Uyarilar(iz.Kopya(), t0.AddSeconds(30), iz.Toplam, 10).Any(x => x.Seviye == 2), "Duyuru zaman aşımı uyarısı");
                kontrol(Degerlendirme.Uyarilar(new List<PtpSaat>(), t0, 0, 10).Any(x => x.Seviye == 2), "Hiç paket yok uyarısı");
                kontrol(PortBilgi.PidBul("  Proto  Local Address   Foreign Address  State  PID\r\n  UDP    0.0.0.0:319    *:*    4321\r\n  UDP    0.0.0.0:3190   *:*    11\r\n  UDP    [::]:320   *:*    77", 319).SequenceEqual(new[] { 4321 }), "netstat PID ayrıştırma");

                // Gerçek soket: port paylaşımı ve uçtan uca alma (yüksek portlarda)
                var p1 = new Izleyici { OlayPortu = 41319, GenelPortu = 41320, Coklu = false, Paylas = true };
                var p2 = new Izleyici { OlayPortu = 41319, GenelPortu = 41320, Coklu = false, Paylas = true };
                bool paylasimOk = true;
                try { p1.Baslat(); p2.Baslat(); } catch { paylasimOk = false; }
                kontrol(paylasimOk, "Paylaşımlı modda iki program aynı portu açabilir");
                p2.Durdur();
                using (var u = new UdpClient()) u.Send(ann, ann.Length, new IPEndPoint(IPAddress.Loopback, 41320));
                for (int i = 0; i < 40 && p1.Kopya().Count == 0; i++) Thread.Sleep(50);
                kontrol(p1.Kopya().Count == 1, "UDP üzerinden Announce alındı");
                p1.Durdur();
                Thread.Sleep(100);
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    var e1 = new Izleyici { OlayPortu = 41319, GenelPortu = 41320, Coklu = false, Paylas = false };
                    var e2 = new Izleyici { OlayPortu = 41319, GenelPortu = 41320, Coklu = false, Paylas = false };
                    bool ikinciAcildi = true;
                    e1.Baslat();
                    try { e2.Baslat(); } catch { ikinciAcildi = false; }
                    kontrol(!ikinciAcildi, "Paylaşımsız modda port meşgulse hata verir");
                    e2.Durdur(); e1.Durdur();
                }

                // Master: yerel dinleyici üzerinden Delay_Req'e cevap ve pasif kalma
                var mi = new Izleyici { OlayPortu = 41419, GenelPortu = 41420, Coklu = false, Paylas = true };
                mi.Baslat();
                var mas = new PtpMaster { Iz = mi, Domain = 0, Hedef = IPAddress.Loopback, SyncLog = -3, AnnounceLog = -2 };
                mas.Baslat();
                Thread.Sleep(600);
                kontrol(mas.Gonderilen > 4 && !mas.Pasif, "Master Announce/Sync/Follow_Up gönderiyor");
                var iyi = Ptp.AnnounceYap(0, Hex("0000000000000009"), 1, -2, 10, 6, 0x21, 100, 10, 37, 0x20);
                mi.Isle(iyi, iyi.Length, ep1, Zaman.Simdi());
                Thread.Sleep(400);
                kontrol(mas.Pasif, "Daha iyi master görülünce pasife geçer");
                mas.Durdur(); mi.Durdur();

                // Seçilen grandmaster değişimi
                {
                    var gt = new GmTakip(); var g0 = Zaman.Simdi();
                    Func<string, double, DateTime, List<AlanOzet>> oz1 = (gm, fark, an) =>
                    {
                        var an1 = Ptp.Coz(Ptp.AnnounceYap(0, Hex(gm), 1, 1, 128, 6, 0x21, 100, 128, 37, 0x20), 64);
                        var sa = new PtpSaat { SonAnnounce = an1, PtpFarkSn = fark, FarkZamani = an };
                        var o = new AlanOzet { Alan = "d0", EnIyi = sa }; o.Masterlar.Add(sa);
                        return new List<AlanOzet> { o };
                    };
                    bool ilk = gt.Bak(oz1("0000000000000001", 0.0004, g0), g0).Count == 0 && gt.Bak(oz1("0000000000000002", 0.0004, g0), g0.AddSeconds(1)).Count == 0;
                    kontrol(ilk, "İlk saniyelerdeki master sırası değişim sayılmaz");
                    gt.Bak(new List<AlanOzet> { new AlanOzet { Alan = "d0" } }, g0.AddSeconds(8));
                    // yeni grandmaster'ın eski (bayat) farkı kullanılmaz, yenisi beklenir
                    bool bekler = gt.Bak(oz1("0000000000000003", 0.5, g0), g0.AddSeconds(10)).Count == 0;
                    var dg = gt.Bak(oz1("0000000000000003", 0.012, g0.AddSeconds(11)), g0.AddSeconds(11));
                    kontrol(bekler && dg.Count == 1 && dg[0].Metin.Contains("00:00:00:00:00:00:00:02 → 00:00:00:00:00:00:00:03") && dg[0].Metin.Contains(Degerlendirme.FarkYazi(0.0004)) && dg[0].Metin.Contains(Degerlendirme.FarkYazi(0.012)), "GM değişimi: önceki ve sonraki farkla bir kez bildirilir");
                    kontrol(gt.Bak(oz1("0000000000000003", 0.012, g0.AddSeconds(12)), g0.AddSeconds(12)).Count == 0, "Aynı GM: yeni bildirim yok");

                    var ky = new Kayitci { AralikSn = 60, Excel = false, Metin = false, Klasor = Path.GetTempPath(), KartBilgi = "Test" };
                    var ky0 = new DateTime(2027, 1, 1, 10, 0, 0);
                    var ozt = oz1("0000000000000003", 0.012, g0);
                    ky.Baslat(ky0);
                    ky.Tik(ky0, ozt, new List<Uyari>(), 1, 1);
                    ky.GmDegisti("d0");
                    ky.Tik(ky0.AddSeconds(5), ozt, new List<Uyari>(), 2, 1);
                    ky.Tik(ky0.AddSeconds(6), ozt, new List<Uyari>(), 3, 1);
                    ky.Tik(ky0.AddSeconds(60), ozt, new List<Uyari>(), 4, 1);
                    kontrol(ky.Ornekler.Count == 3 && ky.Ornekler[1][15] == Dil.T("GM değişti", "GM changed", "GM gewechselt") && ky.OrnekStil[1] == 6, "Zaman çizelgesi: değişim anında renkli satır, aralık bozulmaz");
                }

                // Excel: çok sütun ve çok sayfa
                kontrol(Excel.Sutun(0) == "A" && Excel.Sutun(11) == "L" && Excel.Sutun(25) == "Z" && Excel.Sutun(26) == "AA" && Excel.Sutun(701) == "ZZ", "Excel sütun harfleri");
                string gk = Path.Combine(Path.GetTempPath(), "ptp_test_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(gk);
                var x12 = Path.Combine(gk, "liste.xlsx");
                Excel.XlsxYaz(x12, new List<string[]> { Enumerable.Repeat("a", 12).ToArray(), Enumerable.Repeat("b", 12).ToArray() }, new List<int[]> { new int[12], new int[12] }, Enumerable.Repeat(10.0, 12).ToArray(), 2, "PTP");
                kontrol(File.Exists(x12), "Excel'e aktar: 12 sütun");

                // Kayıt: olay, uyarı başlangıç / bitiş, aralıklı özet, dosyalar
                var kz = new Izleyici();
                var tk = Zaman.Simdi();
                kz.Isle(ann, ann.Length, ep1, tk); kz.Isle(sync, sync.Length, ep1, tk);
                var kay = new Kayitci { Sure = TimeSpan.FromMinutes(10), AralikSn = 10, Excel = true, Metin = true, Klasor = gk, KartBilgi = "Test" };
                var y0 = new DateTime(2026, 12, 14, 10, 0, 0);
                kay.Baslat(y0);
                kay.Olay(y0, "Dinleme başladı");
                var u1k = new List<Uyari> { new Uyari { Seviye = 1, Metin = "Sync mesajları beklenenden seyrek (3.2/s, beklenen 8/s)." } };
                var u2k = new List<Uyari> { new Uyari { Seviye = 1, Metin = "Sync mesajları beklenenden seyrek (2.9/s, beklenen 8/s)." } };
                var ozk = Degerlendirme.Ozetler(kz.Kopya(), tk);
                for (int i = 0; i < 25; i++) kay.Tik(y0.AddSeconds(i), ozk, i < 5 ? new List<Uyari>() : i < 10 ? (i % 2 == 0 ? u1k : u2k) : new List<Uyari>(), 100 + i, 1);
                kontrol(kay.Ornekler.Count == 3, "Kayıt: 10 s aralıkla 3 özet (25 s)");
                kontrol(kay.Olaylar.Count(o => o[1].StartsWith("Uyarı başladı")) == 1 && kay.Olaylar.Count(o => o[1].StartsWith("Uyarı bitti")) == 1 && kay.UyariSayisi == 1, "Kayıt: değişen sayılar aynı uyarı sayılır, başlangıç ve bitiş");
                kontrol(!kay.Bitti(y0.AddMinutes(9)) && kay.Bitti(y0.AddMinutes(10)) && !new Kayitci().Bitti(DateTime.MaxValue.AddDays(-1)), "Kayıt: süre dolunca biter, sınırsız kayıt bitmez");
                var kd = kay.Bitir(y0.AddSeconds(25), kz.Kopya(), 125, "test");
                kontrol(kd.Count == 2 && File.Exists(kay.LogYolu) && File.Exists(kay.ExcelYolu), "Kayıt: .log ve .xlsx yazıldı");
                var logMetin = File.ReadAllText(kay.LogYolu);
                kontrol(logMetin.Contains("Dinleme başladı") && logMetin.Contains("00:1D:C1:FF:FE:12:34:56") && logMetin.Contains("10:00:20"), "Kayıt: log içeriği (olay, GM, zaman)");
                using (var z = new ZipArchive(File.OpenRead(kay.ExcelYolu), ZipArchiveMode.Read))
                {
                    string wb; using (var r = new StreamReader(z.GetEntry("xl/workbook.xml").Open())) wb = r.ReadToEnd();
                    string s2; using (var r = new StreamReader(z.GetEntry("xl/worksheets/sheet2.xml").Open())) s2 = r.ReadToEnd();
                    kontrol(z.Entries.Count(e => e.FullName.StartsWith("xl/worksheets/sheet")) == 4 && Regex.Matches(wb, "<sheet ").Count == 4, "Kayıt Excel: 4 sayfa");
                    kontrol(Regex.Matches(s2, "<row ").Count == 5 && s2.Contains("00:1D:C1:FF:FE:12:34:56"), "Kayıt Excel: zaman çizelgesi satırları");
                }
                try { Directory.Delete(gk, true); } catch { }

                // Masaüstü kısayolu (geçici klasörde) ve güncellemeden sonra yeni exe'ye çevrilmesi
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    string kl = Path.Combine(Path.GetTempPath(), "technoscope-kisayol-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(kl);
                    try
                    {
                        string lnk = Guncelleme.MasaustuKisayolu(kl), exe = Path.GetFullPath(Application.ExecutablePath), yeniExe = Path.GetFullPath(Path.Combine(kl, "Technoscope_PTP_Monitor_v99.9.exe"));
                        Func<string> hedef = () =>
                        {
                            var t = Type.GetTypeFromProgID("WScript.Shell");
                            var k = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, Activator.CreateInstance(t), new object[] { lnk });
                            return (string)k.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, k, null);
                        };
                        kontrol(Path.GetFileName(lnk) == "PTP Monitor.lnk", "Kısayolun adı PTP Monitor");
                        string eskiLnk = Path.Combine(kl, "Technoscope PTP Monitor.lnk");
                        File.Move(lnk, eskiLnk); Guncelleme.KisayoluAdlandir(kl);
                        kontrol(File.Exists(lnk) && !File.Exists(eskiLnk), "Eski adlı kısayol yeni adı alır");
                        File.Copy(lnk, eskiLnk); Guncelleme.MasaustuKisayolu(kl);
                        kontrol(File.Exists(lnk) && !File.Exists(eskiLnk), "İkinci kısayol kalmaz");
                        kontrol(File.Exists(lnk) && string.Equals(hedef(), exe, StringComparison.OrdinalIgnoreCase), "Masaüstü kısayolu programı gösterir");
                        Guncelleme.KisayollariDuzelt(exe, yeniExe, kl);
                        kontrol(string.Equals(hedef(), yeniExe, StringComparison.OrdinalIgnoreCase), "Güncellemeden sonra kısayol yeni sürümü gösterir");
                    }
                    finally { try { Directory.Delete(kl, true); } catch { } }
                }

                kontrol(AnaForm.TepsiyeGider(CloseReason.UserClosing, true, false, false) && !AnaForm.TepsiyeGider(CloseReason.UserClosing, false, false, false)
                    && !AnaForm.TepsiyeGider(CloseReason.WindowsShutDown, true, false, false) && !AnaForm.TepsiyeGider(CloseReason.ApplicationExitCall, true, false, false)
                    && !AnaForm.TepsiyeGider(CloseReason.UserClosing, true, true, false) && !AnaForm.TepsiyeGider(CloseReason.UserClosing, true, false, true), "Çarpı yalnız seçiliyse saatin yanına küçültür");
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    string tek = "TechnoscopePtpMonitor.Test." + Guid.NewGuid().ToString("N");
                    kontrol(!AnaForm.OneCagir(tek) && AnaForm.TekKopyaAl(tek) && !AnaForm.TekKopyaAl(tek) && AnaForm.OneCagir(tek), "İkinci kopya anlaşılır ve açık olan çağrılır");
                }
                if (Environment.OSVersion.Platform == PlatformID.Win32NT && IsAdmin())
                {
                    string ad = WindowsBaslat.Ad;
                    WindowsBaslat.Ad = "PTP Monitor test " + Guid.NewGuid().ToString("N");
                    try
                    {
                        bool once = WindowsBaslat.Acik;
                        WindowsBaslat.Ayarla(true); bool acik = WindowsBaslat.Acik;
                        WindowsBaslat.Duzelt("yok"); bool durur = WindowsBaslat.Acik;
                        WindowsBaslat.Ayarla(false);
                        kontrol(!once && acik && durur && !WindowsBaslat.Acik, "Windows ile başlat görevi kurulur ve silinir");
                    }
                    finally { try { WindowsBaslat.Ayarla(false); } catch { } WindowsBaslat.Ad = ad; }
                }

                foreach (var kod in Dil.Kodlar)
                {
                    var kmd = Kilavuz.Md(kod);
                    var html = kmd == null ? "" : Kilavuz.Html(kmd);
                    var eksik = new[] { "hizli", "kart", "dante", "tablo", "uyarilar", "kayit", "master", "sorunlar" }.Where(x => !html.Contains("id=\"" + x + "\"")).ToList();
                    kontrol(kmd != null && eksik.Count == 0, "Kılavuz gömülü (" + kod + ")" + (eksik.Count > 0 ? " eksik: " + string.Join(",", eksik) : ""));
                }
            }
            catch (Exception ex) { kontrol(false, "İstisna: " + ex); }
            sb.AppendLine(ok ? "SONUC: BASARILI" : "SONUC: BASARISIZ");
            try { File.WriteAllText(dosya, sb.ToString(), Encoding.UTF8); } catch { }
            Console.Write(sb.ToString());
            return ok ? 0 : 1;
        }

        // Web sitesi için örnek verili ekran görüntüsü:  --ekran dosya.png tr|en|de acik|koyu
        static int EkranGoruntusu(string[] a)
        {
            try
            {
                Dil.K = Math.Max(0, Array.IndexOf(Dil.Kodlar, a.Length > 2 ? a[2] : "tr"));
                Tema.Koyu = a.Length > 3 && a[3] == "koyu";
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AnaForm.Demo = true;
                using (var f = new AnaForm { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), ShowInTaskbar = false })
                {
                    f.Show();
                    for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(20); }
                    f.CizimeHazirla();
                    using (var tum = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(tum, new Rectangle(Point.Empty, f.Size));
                        var ic = f.PointToScreen(Point.Empty);
                        var kayma = new Point(ic.X - f.Left, ic.Y - f.Top);
                        using (var b = tum.Clone(new Rectangle(kayma, f.ClientSize), tum.PixelFormat))
                            b.Save(a[1], System.Drawing.Imaging.ImageFormat.Png);
                    }
                    f.Close();
                }
                return 0;
            }
            catch (Exception ex) { Console.WriteLine(ex); return 1; }
        }
    }

    // ================= Ana pencere =================
    class AnaForm : Form
    {
        static readonly Color Koyu = Tema.Baslik;
        static readonly Color AcikMavi = Color.FromArgb(150, 200, 255);
        static Color Zemin { get { return Tema.Zemin; } }
        static Color Metin { get { return Tema.Metin; } }
        static Color Kirmizi { get { return Tema.Kirmizi; } }
        static Color Yesil { get { return Tema.Yesil; } }
        static Color Turuncu { get { return Tema.Koyu ? Color.FromArgb(255, 190, 90) : Color.FromArgb(190, 110, 0); } }
        static readonly Color Mavi = Tema.Mavi;

        public static bool Demo; // ekran görüntüsü için örnek veri
        bool tepsiAcik, acilisTepsi, cikiliyor;
        NotifyIcon tepsi;

        // Yalnız kullanıcının çarpısı küçültür: güncelleme, Windows'un kapanması ve dil / tema yenilemesi kapatır
        internal static bool TepsiyeGider(CloseReason neden, bool secili, bool yeniliyor, bool cikis) { return secili && neden == CloseReason.UserClosing && !yeniliyor && !cikis; }

        void TepsiyeKucult()
        {
            Hide();
            if (tepsi == null)
            {
                var menu = new ContextMenuStrip();
                menu.Items.Add(Dil.T("Programı aç", "Open", "Öffnen"), null, (o, e) => AnaGoster());
                menu.Items.Add(Dil.T("Çıkış", "Exit", "Beenden"), null, (o, e) => { cikiliyor = true; Close(); });
                tepsi = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = Baslik, ContextMenuStrip = menu, Visible = true };
                tepsi.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) AnaGoster(); };
            }
        }

        void TepsiKaldir()
        {
            if (tepsi == null) return;
            var menu = tepsi.ContextMenuStrip; tepsi.Visible = false; tepsi.Dispose(); tepsi = null;
            if (menu != null && IsHandleCreated && !IsDisposed) BeginInvoke((Action)menu.Dispose);   // menü kendi tıklaması bitmeden atılmasın
        }

        void AnaGoster()
        {
            Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate(); TepsiKaldir();
        }

        // Tek kopya: ilk açılan program işareti tutar; sonradan açılan, onu öne çağırıp kapanır
        const string TekKopyaAdi = "TechnoscopePtpMonitor.TekKopya";
        static EventWaitHandle tekKopya;
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int islem);

        internal static bool TekKopyaAl(string ad)
        {
            bool ilk;
            EventWaitHandle h;
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                // Program yönetici olarak çalışır; kısayola basan yetkisiz süreç de işaret verebilsin diye kullanıcıya izin verilir
                var izin = new System.Security.AccessControl.EventWaitHandleSecurity();
                izin.AddAccessRule(new System.Security.AccessControl.EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User,
                    System.Security.AccessControl.EventWaitHandleRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
                h = new EventWaitHandle(false, EventResetMode.AutoReset, ad, out ilk, izin);
            }
            else h = new EventWaitHandle(false, EventResetMode.AutoReset, ad, out ilk);
            if (ilk) tekKopya = h; else h.Close();
            return ilk;
        }

        // Çalışan programı öne çağırır; program yoksa false
        internal static bool OneCagir(string ad = TekKopyaAdi)
        {
            try
            {
                using (var h = EventWaitHandle.OpenExisting(ad))
                {
                    try { AllowSetForegroundWindow(-1); } catch { }
                    h.Set();
                }
                return true;
            }
            catch { return false; }
        }

        // false dönerse ikinci kopyadır, kapanmalıdır. Güncellemenin açtığı yeni sürüm her zaman devam eder.
        internal static bool IlkKopya(string[] args)
        {
            try
            {
                if (TekKopyaAl(TekKopyaAdi)) return true;
                if (args.Contains("--eskisini-sil")) { tekKopya = EventWaitHandle.OpenExisting(TekKopyaAdi); return true; }
                if (args.Length == 0) OneCagir();
                return false;
            }
            catch { return true; }
        }

        void TekKopyaBekle()
        {
            if (tekKopya == null) return;
            var saat = new System.Windows.Forms.Timer { Interval = 300 };
            saat.Tick += (o, e) => { if (tekKopya.WaitOne(0)) AnaGoster(); };
            FormClosed += (o, e) => saat.Dispose();
            saat.Start();
        }

        internal static bool AcilisTepsiOku()
        {
            try { return File.Exists(AyarDosyasi) && File.ReadAllLines(AyarDosyasi, Encoding.UTF8).Contains("N|acilisTepsi|1"); }
            catch { return false; }
        }
        protected override void OnLoad(EventArgs e) { Tema.Uygula(this); base.OnLoad(e); if (Demo) DemoDoldur(); }
        internal static readonly string AyarDosyasi = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Technoscope", "PtpKontrol.txt");
        public static string Baslik { get { return "PTP Monitor"; } }
        const string KuralAdi = "Technoscope PTP Monitor";
        const string EskiKuralAdi = "Technoscope PTP Monitor"; // v1.1 ve öncesi

        const string YouTubeAdres = "https://www.youtube.com/@Technoscope_Tv";
        const string InstagramAdres = "https://www.instagram.com/technoscope_tv/";
        const string FacebookAdres = "https://www.facebook.com/profile.php?id=61595733611951";
        const string GitHubAdres = "https://github.com/Technoscope-Tv/ptp-monitor";
        const string MailAdres = "info@technoscopetv.com";

        Izleyici Iz;
        PtpMaster Mas;
        DateTime basladi;
        ComboBox cmbKart, cmbProfil;
        CheckBox chkPaylas;
        Button btnBaslat, btnYenile, btnExcel, btnTemizle, btnMaster, btnKayit;
        Kayitci kayit;
        readonly GmTakip gmTakip = new GmTakip();
        int kSure = 15, kAralik = 10;
        bool kExcel = true, kMetin = true, kAc = true, kapaniyor;
        string kKlasor = "";
        Label lblKart, lblDurum, lblAltDurum, lblOzet, lblUyari, lblSayac, lblMaster;
        NumericUpDown nudDomain, nudP1, nudP2, nudSinif;
        ListView lv;
        TextBox txtLog;
        System.Windows.Forms.Timer zamanlayici;
        DateTime sonTik;

        public AnaForm()
        {
            Text = Baslik;
            TekKopyaBekle();
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            if (Program.SonKonum.HasValue) { StartPosition = FormStartPosition.Manual; Location = Program.SonKonum.Value; }
            else StartPosition = FormStartPosition.CenterScreen;
            BackColor = Zemin;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            ClientSize = new Size(980, 734);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---- Başlık ----
            var header = new Panel { Location = new Point(0, 0), Size = new Size(980, 118), BackColor = Koyu, Tag = "baslik" };
            Controls.Add(header);
            var pic = new PictureBox { Location = new Point(16, 11), Size = new Size(96, 96), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Koyu };
            try
            {
                var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png");
                if (s != null) pic.Image = Image.FromStream(s);
            }
            catch { }
            header.Controls.Add(pic);
            var cmbDil = new ComboBox { Location = new Point(864, 12), Size = new Size(102, 24), DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f) };
            cmbDil.Items.AddRange(Dil.Adlar);
            cmbDil.SelectedIndex = Dil.K;
            cmbDil.SelectedIndexChanged += (o, e) =>
            {
                if (cmbDil.SelectedIndex == Dil.K) return;
                if (Iz != null)
                {
                    MessageBox.Show(this, Dil.T("Dili değiştirmek için önce dinlemeyi durdurun.", "Stop listening before changing the language.", "Vor dem Sprachwechsel bitte das Mithören stoppen."), Baslik);
                    cmbDil.SelectedIndex = Dil.K;
                    return;
                }
                Dil.K = cmbDil.SelectedIndex;
                AyarlariKaydet();
                Program.Yeniden = true;
                Program.SonKonum = Location;
                BeginInvoke((Action)Close);
            };
            header.Controls.Add(cmbDil);
            header.Controls.Add(Tema.Dugmesi(new Point(828, 12), () =>
            {
                if (Iz != null)
                {
                    Tema.Koyu = !Tema.Koyu;
                    MessageBox.Show(this, Dil.T("Temayı değiştirmek için önce dinlemeyi durdurun.", "Stop listening before changing the theme.", "Vor dem Designwechsel bitte das Mithören stoppen."), Baslik);
                    return;
                }
                AyarlariKaydet();
                Program.Yeniden = true;
                Program.SonKonum = Location;
                BeginInvoke((Action)Close);
            }));
            var btnYardim = new Button
            {
                Text = "?", Location = new Point(792, 12), Size = new Size(30, 24), Tag = "sabit", FlatStyle = FlatStyle.Flat, BackColor = Tema.Baslik, ForeColor = Color.White,
                Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), TabStop = false
            };
            btnYardim.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 120);
            new ToolTip().SetToolTip(btnYardim, Dil.T("Kılavuz (F1)", "Manual (F1)", "Handbuch (F1)"));
            btnYardim.Click += (o, e) => KilavuzForm.Goster(null);
            header.Controls.Add(btnYardim);
            KeyPreview = true;
            KeyDown += (o, e) => { if (e.KeyCode == Keys.F1) { e.Handled = true; KilavuzForm.Goster(null); } };
            SosyalEkle(header, 870, () => Iz != null || Mas != null);
            header.Controls.Add(new Label { Text = Dil.T("PTP Monitor", "PTP Monitor", "PTP-Monitor"), Location = new Point(126, 22), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 20f), BackColor = Koyu });
            header.Controls.Add(new Label { Text = Dil.T("Ağdaki PTP saatlerini izler · ST 2110, AES67, Dante", "Monitors the PTP clocks on the network · ST 2110, AES67, Dante", "Überwacht die PTP-Uhren im Netz · ST 2110, AES67, Dante"), Location = new Point(129, 64), AutoSize = true, ForeColor = AcikMavi, Font = new Font("Segoe UI", 10.5f), BackColor = Koyu });
            var lblBy = new Label { Text = "by Kamil Özgen  ·  Technoscope  ·  v" + Assembly.GetExecutingAssembly().GetName().Version.ToString(2), Location = new Point(129, 86), AutoSize = true, ForeColor = Color.FromArgb(120, 140, 170), Font = new Font("Segoe UI", 9f), BackColor = Koyu };
            header.Controls.Add(lblBy);
            Guncelleme.Bagla(this, lblBy, () => Iz != null || Mas != null, Baslik, OnceDurdur);

            // ---- Açıklama ----
            Controls.Add(new Label
            {
                Text = Dil.T("Ağdaki PTP grandmaster'larını ve istemcileri gösterir, sorunlarda uyarır. Sadece dinler; Master modunu açmadıkça ağa hiçbir şey göndermez.",
                             "Shows the PTP grandmasters and clients on the network and warns about problems. It only listens; nothing is sent unless you turn on Master mode.",
                             "Zeigt PTP-Grandmaster und Clients im Netz und warnt bei Problemen. Hört nur mit; ohne Master-Modus wird nichts gesendet."),
                Location = new Point(16, 126), Size = new Size(948, 22), ForeColor = Color.FromArgb(60, 70, 85)
            });

            var p = new Panel { Location = new Point(12, 152), Size = new Size(956, 534), BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(p);
            int y = 10;
            p.Controls.Add(new Label { Text = Dil.T("Ağ kartı", "Network card", "Netzwerkkarte"), Location = new Point(12, y + 3), AutoSize = true });
            cmbKart = new ComboBox { Location = new Point(190, y), Size = new Size(560, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbKart.SelectedIndexChanged += (o, e) => KartBilgisi();
            p.Controls.Add(cmbKart);
            btnYenile = new Button { Text = Dil.T("Yenile", "Refresh", "Aktualisieren"), Location = new Point(758, y - 1), Size = new Size(108, 28), FlatStyle = FlatStyle.System };
            btnYenile.Click += (o, e) => KartlariYukle(SeciliId());
            p.Controls.Add(btnYenile);
            y += 30;
            lblKart = new Label { Location = new Point(190, y), Size = new Size(750, 22), ForeColor = Color.FromArgb(60, 70, 85) };
            p.Controls.Add(lblKart);
            y += 24;
            chkPaylas = new CheckBox
            {
                Text = Dil.T("Dante Controller / Dante Virtual Soundcard açık (319/320 portlarını paylaş)", "Dante Controller / Dante Virtual Soundcard is running (share ports 319/320)", "Dante Controller / Dante Virtual Soundcard läuft (Ports 319/320 teilen)"),
                Location = new Point(190, y), AutoSize = true
            };
            p.Controls.Add(chkPaylas);
            lblSayac = new Label { Location = new Point(700, y + 2), Size = new Size(242, 22), TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(60, 70, 85) };
            p.Controls.Add(lblSayac);
            y += 28;
            btnBaslat = new Button { Text = Dil.T("▶ Dinlemeyi başlat", "▶ Start listening", "▶ Mithören starten"), Location = new Point(190, y), Size = new Size(200, 34), FlatStyle = FlatStyle.Flat, BackColor = Mavi, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 10.5f), Tag = "sabit", Cursor = Cursors.Hand };
            btnBaslat.FlatAppearance.BorderSize = 0;
            btnBaslat.Click += (o, e) => BaslatDurdur();
            p.Controls.Add(btnBaslat);
            lblDurum = new Label { Location = new Point(402, y + 2), Size = new Size(196, 30), Font = new Font("Segoe UI Semibold", 10f), TextAlign = ContentAlignment.MiddleLeft };
            p.Controls.Add(lblDurum);
            btnKayit = new Button { Text = Dil.T("● Kayıt…", "● Log…", "● Protokoll…"), Location = new Point(604, y + 3), Size = new Size(104, 28), FlatStyle = FlatStyle.System };
            new ToolTip().SetToolTip(btnKayit, Dil.T("Belirli bir süre (ör. 15 dakika, 1 saat) olayları ve uyarıları Excel'e ve / veya .log dosyasına kaydet", "Log events and warnings for a set time (e.g. 15 minutes, 1 hour) to Excel and / or a .log file", "Ereignisse und Warnungen für eine Zeit (z. B. 15 Minuten, 1 Stunde) in Excel und / oder eine .log-Datei schreiben"));
            btnKayit.Click += (o, e) => KayitTikla();
            p.Controls.Add(btnKayit);
            btnTemizle = new Button { Text = Dil.T("Listeyi temizle", "Clear list", "Liste leeren"), Location = new Point(714, y + 3), Size = new Size(110, 28), FlatStyle = FlatStyle.System };
            p.Controls.Add(btnTemizle);
            btnExcel = new Button { Text = Dil.T("Excel'e aktar", "Export to Excel", "Nach Excel"), Location = new Point(832, y + 3), Size = new Size(110, 28), FlatStyle = FlatStyle.System };
            p.Controls.Add(btnExcel);

            y = 134;
            lblOzet = new Label { Location = new Point(12, y), Size = new Size(930, 72), Font = new Font("Segoe UI", 9f), BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(6, 3, 6, 3) };
            p.Controls.Add(lblOzet);
            lblUyari = new Label { Location = new Point(12, y + 76), Size = new Size(930, 48), Font = new Font("Segoe UI", 9f) };
            p.Controls.Add(lblUyari);

            y = 260;
            lv = new ListView { View = View.Details, FullRowSelect = true, Location = new Point(12, y), Size = new Size(930, 142), HideSelection = false };
            lv.Columns.Add(Dil.T("Rol", "Role", "Rolle"), 58);
            lv.Columns.Add(Dil.T("Alan", "Domain", "Domain"), 80);
            lv.Columns.Add("IP", 98);
            lv.Columns.Add("Clock ID", 150);
            lv.Columns.Add(Dil.T("Üretici", "Manufacturer", "Hersteller"), 110);
            lv.Columns.Add("P1/P2", 64);
            lv.Columns.Add("Class", 44);
            lv.Columns.Add(Dil.T("Doğruluk", "Accuracy", "Genauigk."), 64);
            lv.Columns.Add("Sync/s", 52);
            lv.Columns.Add("Ann./s", 50);
            lv.Columns.Add(Dil.T("Yakl. fark", "≈ Offset", "Ca. Abw."), 74);
            lv.Columns.Add("Jitter", 60);
            p.Controls.Add(lv);
            var ipucu = new ToolTip();
            ipucu.SetToolTip(lv, Dil.T("Yakl. fark: PTP saati ile bu bilgisayarın saati arasındaki yaklaşık fark (yazılım ölçümü, ms seviyesi).\nJitter: Sync mesajlarının varış aralığındaki sapma.",
                                       "Approx. offset: approximate difference between PTP time and this computer's clock (software measurement, ms level).\nJitter: spread of Sync arrival intervals.",
                                       "Ca. Abw.: ungefähre Differenz zwischen PTP-Zeit und Uhr dieses Computers (Softwaremessung, ms-Bereich).\nJitter: Streuung der Sync-Ankunftsabstände."));

            // ---- Master (simülatör) ----
            y = 418;
            var grp = new GroupBox { Text = Dil.T("PTP Master (simülatör) — sadece test ve lab için", "PTP Master (simulator) — for tests and labs only", "PTP-Master (Simulator) — nur für Tests und Labor"), Location = new Point(12, y), Size = new Size(930, 82) };
            p.Controls.Add(grp);
            grp.Controls.Add(new Label { Text = Dil.T("Profil", "Profile", "Profil"), Location = new Point(12, 28), AutoSize = true });
            cmbProfil = new ComboBox { Location = new Point(64, 24), Size = new Size(240, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbProfil.Items.AddRange(new object[] { "AES67 (domain 0)", "SMPTE ST 2059-2 (domain 127)", Dil.T("IEEE 1588 varsayılan", "IEEE 1588 default", "IEEE 1588 Standard") });
            cmbProfil.SelectedIndexChanged += (o, e) => { if (cmbProfil.SelectedIndex == 1) nudDomain.Value = 127; else nudDomain.Value = 0; };
            grp.Controls.Add(cmbProfil);
            Func<string, int, int, int, int, NumericUpDown> sayi = (ad, x, min, max, deger) =>
            {
                grp.Controls.Add(new Label { Text = ad, Location = new Point(x, 28), AutoSize = true });
                var n = new NumericUpDown { Location = new Point(x + TextRenderer.MeasureText(ad, Font).Width + 2, 24), Size = new Size(56, 26), Minimum = min, Maximum = max, Value = deger };
                grp.Controls.Add(n);
                return n;
            };
            nudDomain = sayi("Domain", 316, 0, 127, 0);
            nudP1 = sayi("P1", 446, 0, 255, 250);
            nudP2 = sayi("P2", 538, 0, 255, 250);
            nudSinif = sayi("Class", 630, 6, 255, 248);
            btnMaster = new Button { Text = Dil.T("Master'ı başlat", "Start master", "Master starten"), Location = new Point(764, 22), Size = new Size(154, 30), FlatStyle = FlatStyle.System, Enabled = false };
            btnMaster.Click += (o, e) => MasterBaslatDurdur();
            grp.Controls.Add(btnMaster);
            lblMaster = new Label { Location = new Point(12, 56), Size = new Size(906, 22), ForeColor = Color.FromArgb(60, 70, 85),
                Text = Dil.T("Önce dinlemeyi başlatın. Varsayılan P1 250 / class 248: ağda gerçek bir grandmaster varsa o kazanır.", "Start listening first. Default P1 250 / class 248: a real grandmaster on the network wins.", "Zuerst Mithören starten. Standard P1 250 / Class 248: ein echter Grandmaster im Netz gewinnt.") };
            grp.Controls.Add(lblMaster);

            // ---- Olay günlüğü ----
            txtLog = new TextBox { Location = new Point(12, 496), Size = new Size(930, 30), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f) };
            p.Controls.Add(txtLog);

            // ---- Alt satır ----
            btnExcel.Click += (o, e) => ExceleAktar();
            btnTemizle.Click += (o, e) => { if (Iz != null) { Iz.Temizle(); gmTakip.Temizle(); if (Mas != null) lock (Iz.Kilit) Iz.Saatler[Mas.Kendisi.Anahtar] = Mas.Kendisi; } lv.Items.Clear(); Yenile(); };
            lblAltDurum = new Label { Location = new Point(16, 711), Size = new Size(724, 20), ForeColor = Color.FromArgb(60, 70, 85) };
            var btnKisayol = new Button { Text = Dil.T("Masaüstüne kısayol oluştur", "Create desktop shortcut", "Desktop-Verknüpfung"), Location = new Point(748, 708), Size = new Size(220, 25), FlatStyle = FlatStyle.System };
            new ToolTip().SetToolTip(btnKisayol, Dil.T("Güncellemeden sonra kısayol kendiliğinden yeni sürümü açar.", "After an update the shortcut opens the new version by itself.", "Nach einem Update öffnet die Verknüpfung von selbst die neue Version."));
            btnKisayol.Click += (o, e) =>
            {
                try
                {
                    Guncelleme.MasaustuKisayolu();
                    lblAltDurum.Text = Dil.T("Masaüstüne kısayol kondu: ", "Shortcut placed on the desktop: ", "Verknüpfung auf dem Desktop angelegt: ") + Guncelleme.KisayolAdi;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Dil.T("Kısayol oluşturulamadı:\n", "The shortcut could not be created:\n", "Die Verknüpfung konnte nicht angelegt werden:\n") + (ex.InnerException ?? ex).Message, Baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            Controls.Add(btnKisayol);
            Controls.Add(lblAltDurum);

            var chkTepsi = new CheckBox { Name = "chkTepsi", Text = Dil.T("Çarpıya basınca kapanmasın, saatin yanında çalışsın", "Close button keeps it running next to the clock", "Schließen: neben der Uhr weiterlaufen"), Location = new Point(16, 688), AutoSize = true };
            var chkBaslat = new CheckBox { Name = "chkBaslat", Text = Dil.T("Windows ile başlat", "Start with Windows", "Mit Windows starten"), AutoSize = true, Checked = !Demo && WindowsBaslat.Acik };
            var chkSaat = new CheckBox { Name = "chkSaat", Text = Dil.T("Windows açılışında saatin yanında başlasın", "At Windows start, stay next to the clock", "Beim Windows-Start neben der Uhr starten"), AutoSize = true };
            Controls.AddRange(new Control[] { chkTepsi, chkBaslat, chkSaat });
            chkBaslat.Location = new Point(chkTepsi.Left + chkTepsi.PreferredSize.Width + 24, 688);
            chkSaat.Location = new Point(chkBaslat.Left + chkBaslat.PreferredSize.Width + 24, 688);

            zamanlayici = new System.Windows.Forms.Timer { Interval = 1000 };
            zamanlayici.Tick += (o, e) => Yenile();

            if (!Demo)
            {
                AyarlariYukle();
                Durum(Dil.T("Dinlemiyor", "Not listening", "Hört nicht mit"), Metin);
                OzetBos();
            }
            chkTepsi.Checked = tepsiAcik; chkSaat.Checked = acilisTepsi;
            chkTepsi.CheckedChanged += (o, e) => { tepsiAcik = chkTepsi.Checked; AyarlariKaydet(); };
            chkSaat.CheckedChanged += (o, e) => { acilisTepsi = chkSaat.Checked; AyarlariKaydet(); };
            chkBaslat.CheckedChanged += (o, e) =>
            {
                try { WindowsBaslat.Ayarla(chkBaslat.Checked); }
                catch (Exception ex) { lblAltDurum.Text = Dil.T("Ayarlanamadı: ", "Could not set: ", "Konnte nicht eingestellt werden: ") + ex.Message; }
            };
            FormClosing += Kapaniyor;
            FormClosed += (o, e) => TepsiKaldir();
            if (Program.Acilista)
            {
                Program.Acilista = false; Opacity = 0;   // pencere görünüp kaybolmasın
                Shown += (o, e) => BeginInvoke((Action)(() => { TepsiyeKucult(); Opacity = 1; }));
            }
        }

        // ---- Ağ kartları ----
        class KartOge
        {
            public NetworkInterface Nic;
            public override string ToString()
            {
                string durum = Nic.OperationalStatus == OperationalStatus.Up ? Dil.T("bağlı", "connected", "verbunden") : Dil.T("bağlı değil", "not connected", "nicht verbunden");
                string tur = Nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : Dil.T("Kablolu", "Wired", "Kabel");
                string ip = "";
                try
                {
                    var a = Nic.GetIPProperties().UnicastAddresses.Where(u => u.Address.AddressFamily == AddressFamily.InterNetwork).Select(u => u.Address.ToString()).ToList();
                    if (a.Count > 0) ip = "  ·  " + string.Join(", ", a);
                }
                catch { }
                return Nic.Name + "   (" + tur + ", " + durum + ")" + ip;
            }
        }

        string SeciliId() { var k = cmbKart.SelectedItem as KartOge; return k != null ? k.Nic.Id : ""; }

        void KartlariYukle(string secId)
        {
            cmbKart.Items.Clear();
            var kartlar = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel && n.Supports(NetworkInterfaceComponent.IPv4))
                .OrderBy(n => n.OperationalStatus == OperationalStatus.Up ? 0 : 1).ThenBy(n => n.Name).ToList();
            int sec = -1;
            for (int i = 0; i < kartlar.Count; i++)
            {
                cmbKart.Items.Add(new KartOge { Nic = kartlar[i] });
                if (kartlar[i].Id == secId) sec = i;
            }
            if (sec < 0 && kartlar.Count > 0) sec = 0;
            if (sec >= 0) cmbKart.SelectedIndex = sec;
            KartBilgisi();
        }

        NetworkInterface Taze()
        {
            string id = SeciliId();
            return NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Id == id);
        }

        static UnicastIPAddressInformation KartAdresi(NetworkInterface n)
        {
            try { return n.GetIPProperties().UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork); }
            catch { return null; }
        }

        void KartBilgisi()
        {
            if (Demo) return;
            var k = Taze();
            if (k == null) { lblKart.Text = Dil.T("Ağ kartı seçin.", "Choose a network card.", "Netzwerkkarte wählen."); return; }
            var a = KartAdresi(k);
            string mac = "";
            try { var b = k.GetPhysicalAddress().GetAddressBytes(); if (b.Length == 6) mac = string.Join(":", b.Select(x => x.ToString("X2"))); } catch { }
            string ip = a == null ? Dil.T("adres yok", "no address", "keine Adresse") : a.Address + (a.IPv4Mask != null ? " / " + a.IPv4Mask : "");
            lblKart.Text = "IP: " + ip + (mac != "" ? "   ·   MAC: " + mac : "") + (k.OperationalStatus == OperationalStatus.Up ? "" : Dil.T("   ·   kablo takılı değil", "   ·   cable not connected", "   ·   Kabel nicht eingesteckt"));
        }

        // ---- Dinleme ----
        void Durum(string s, Color c) { lblDurum.Text = s; lblDurum.ForeColor = c; }
        void LogYaz(string s) { txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n"); if (kayit != null) kayit.Olay(DateTime.Now, s); }

        void KuralAyarla(bool gerekli)
        {
            Ag.Calistir("netsh", "advfirewall firewall delete rule name=\"" + KuralAdi + "\"", null);
            Ag.Calistir("netsh", "advfirewall firewall delete rule name=\"" + EskiKuralAdi + "\"", null);
            if (gerekli)
                Ag.Calistir("netsh", "advfirewall firewall add rule name=\"" + KuralAdi + "\" dir=in action=allow protocol=UDP localport=319,320 program=\"" + Application.ExecutablePath + "\" enable=yes", null);
        }

        void BaslatDurdur() { var g = BaslatDurdurGorev(); }

        async Task BaslatDurdurGorev()
        {
            if (Iz != null) { Durdur(Dil.T("Dinleme durduruldu.", "Listening stopped.", "Mithören gestoppt."), Metin); return; }
            var k = Taze();
            var adr = k == null ? null : KartAdresi(k);
            if (adr == null)
            {
                Durum(Dil.T("Seçili kartın IPv4 adresi yok.", "The selected card has no IPv4 address.", "Die gewählte Karte hat keine IPv4-Adresse."), Kirmizi);
                return;
            }
            btnBaslat.Enabled = false;
            Durum(Dil.T("Başlatılıyor…", "Starting…", "Startet…"), Metin);
            await Task.Run(() => KuralAyarla(true));
            var iz = new Izleyici { Kart = adr.Address, Paylas = chkPaylas.Checked };
            try { iz.Baslat(); }
            catch (SocketException ex)
            {
                btnBaslat.Enabled = true;
                string sahip = await Task.Run(() => { var s = PortBilgi.Sahipler(319); var s2 = PortBilgi.Sahipler(320); return string.Join(", ", new[] { s, s2 }.Where(x => x != "").Distinct()); });
                string kim = sahip != "" ? Dil.T("Kullanan: ", "Used by: ", "Belegt von: ") + sahip + ". " : "";
                if (!chkPaylas.Checked)
                {
                    Durum(Dil.T("Port 319/320 meşgul", "Port 319/320 busy", "Port 319/320 belegt"), Kirmizi);
                    LogYaz(Dil.T("PTP portları başka bir program tarafından kullanılıyor. ", "The PTP ports are used by another program. ", "Die PTP-Ports werden von einem anderen Programm belegt. ") + kim +
                           Dil.T("\"Dante Controller … açık\" kutusunu işaretleyip tekrar deneyin.", "Tick \"Dante Controller … running\" and try again.", "\"Dante Controller … läuft\" ankreuzen und erneut versuchen."));
                }
                else
                {
                    Durum(Dil.T("Port açılamadı", "Could not open port", "Port nicht verfügbar"), Kirmizi);
                    LogYaz(Dil.T("Port paylaşımlı modda da açılamadı; başka bir program portu özel olarak kullanıyor. ", "The port could not be opened even in shared mode; another program holds it exclusively. ", "Port auch geteilt nicht verfügbar; ein anderes Programm belegt ihn exklusiv. ") + kim +
                           Dil.T("O programı kapatın. (", "Close that program. (", "Dieses Programm schließen. (") + ex.SocketErrorCode + ")");
                }
                await Task.Run(() => KuralAyarla(false));
                return;
            }
            Iz = iz;
            basladi = sonTik = DateTime.UtcNow;
            btnBaslat.Enabled = true;
            btnBaslat.Text = Dil.T("■ Durdur", "■ Stop", "■ Stopp"); btnBaslat.BackColor = Kirmizi;
            cmbKart.Enabled = btnYenile.Enabled = chkPaylas.Enabled = false;
            btnMaster.Enabled = true;
            Durum(Dil.T("✓ Dinleniyor: ", "✓ Listening: ", "✓ Hört mit: ") + adr.Address, Yesil);
            LogYaz(Dil.T("Dinleme başladı", "Listening started", "Mithören gestartet") + ": " + adr.Address + " · 224.0.1.129 · UDP 319/320" + (chkPaylas.Checked ? Dil.T(" (port paylaşımlı)", " (shared ports)", " (Ports geteilt)") : ""));
            lblAltDurum.Text = Dil.T("İlk sonuçlar birkaç saniye içinde gelir.", "First results arrive within a few seconds.", "Erste Ergebnisse in wenigen Sekunden.");
            zamanlayici.Start();
        }

        void Durdur(string mesaj, Color renk)
        {
            if (kayit != null) KayitBitir(Dil.T("dinleme durduruldu", "listening stopped", "Mithören gestoppt"), !kapaniyor);
            if (Mas != null) MasterDurdur();
            zamanlayici.Stop();
            if (Iz != null) { Iz.Durdur(); Iz = null; }
            gmTakip.Temizle();
            KuralAyarla(false);
            btnBaslat.Text = Dil.T("▶ Dinlemeyi başlat", "▶ Start listening", "▶ Mithören starten"); btnBaslat.BackColor = Mavi;
            cmbKart.Enabled = btnYenile.Enabled = chkPaylas.Enabled = true;
            btnMaster.Enabled = false;
            Durum(mesaj, renk);
            LogYaz(mesaj);
        }

        // ---- Master modu ----
        void MasterBaslatDurdur()
        {
            if (Mas != null) { MasterDurdur(); return; }
            if (Iz == null) return;
            var ozet = Degerlendirme.Ozetler(Iz.Kopya(), Zaman.Simdi());
            int dom = (int)nudDomain.Value;
            var mevcut = ozet.FirstOrDefault(o => o.Alan == "PTPv2 · domain " + dom && o.Masterlar.Count > 0);
            string uyari = Dil.T("Bu bilgisayar ağa PTP master olarak yayın yapacak (domain ", "This computer will broadcast as a PTP master (domain ", "Dieser Computer sendet als PTP-Master (Domain ") + dom + ", P1 " + nudP1.Value + ", class " + nudSinif.Value + ").\n\n" +
                Dil.T("Yazılım zaman damgası kullanıldığı için doğruluk sınırlıdır; sadece test ve lab için kullanın. Canlı yayın ağında açmayın.", "Software timestamps limit the accuracy; use for tests and labs only. Do not enable on a live production network.", "Wegen Software-Zeitstempeln ist die Genauigkeit begrenzt; nur für Tests und Labor. Nicht im Live-Netz verwenden.") +
                (mevcut != null ? "\n\n" + Dil.T("DİKKAT: Bu domain'de zaten bir master var: ", "WARNING: this domain already has a master: ", "ACHTUNG: In dieser Domain gibt es bereits einen Master: ") + mevcut.EnIyi.SonAnnounce.GmId + " (P1 " + mevcut.EnIyi.SonAnnounce.Oncelik1 + ")" : "") +
                "\n\n" + Dil.T("Devam edilsin mi?", "Continue?", "Fortfahren?");
            if (MessageBox.Show(this, uyari, Baslik, MessageBoxButtons.YesNo, mevcut != null ? MessageBoxIcon.Warning : MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            byte[] mac = null;
            try { var k = Taze(); if (k != null) mac = k.GetPhysicalAddress().GetAddressBytes(); } catch { }
            int pr = cmbProfil.SelectedIndex;
            Mas = new PtpMaster
            {
                Iz = Iz, Domain = dom, Oncelik1 = (int)nudP1.Value, Oncelik2 = (int)nudP2.Value, Sinif = (int)nudSinif.Value,
                SyncLog = pr == 2 ? 0 : -3, AnnounceLog = pr == 1 ? -2 : 1, ClockId = Ptp.ClockIdMac(mac)
            };
            try { Mas.Baslat(); }
            catch (Exception ex) { Mas = null; LogYaz(ex.Message); return; }
            btnMaster.Text = Dil.T("Master'ı durdur", "Stop master", "Master stoppen");
            cmbProfil.Enabled = nudDomain.Enabled = nudP1.Enabled = nudP2.Enabled = nudSinif.Enabled = false;
            LogYaz(Dil.T("Master başladı: ", "Master started: ", "Master gestartet: ") + Mas.ClockIdYazi + " · domain " + dom + " · P1 " + Mas.Oncelik1 + " · class " + Mas.Sinif);
        }

        void MasterDurdur()
        {
            if (Mas == null) return;
            Mas.Durdur();
            LogYaz(Dil.T("Master durduruldu (", "Master stopped (", "Master gestoppt (") + Mas.Gonderilen + Dil.T(" paket gönderildi, ", " packets sent, ", " Pakete gesendet, ") + Mas.Cevaplanan + " Delay_Resp).");
            Mas = null;
            btnMaster.Text = Dil.T("Master'ı başlat", "Start master", "Master starten");
            cmbProfil.Enabled = nudDomain.Enabled = nudP1.Enabled = nudP2.Enabled = nudSinif.Enabled = true;
            lblMaster.ForeColor = Color.FromArgb(60, 70, 85);
            Tema.Uygula(this);
            lblMaster.Text = Dil.T("Master durdu.", "Master stopped.", "Master gestoppt.");
        }

        // ---- Ekranı yenile (saniyede bir) ----
        void Yenile()
        {
            if (Iz == null) return;
            var simdi = DateTime.UtcNow;
            Iz.Hizlar((simdi - sonTik).TotalSeconds);
            sonTik = simdi;
            string o;
            while (Iz.Olaylar.TryDequeue(out o)) LogYaz(o);
            var liste = Iz.Kopya();
            var zs = Zaman.Simdi();
            var ozetler = Degerlendirme.Ozetler(liste, zs);
            var uyarilar = Degerlendirme.Uyarilar(liste, zs, Iz.Toplam, (simdi - basladi).TotalSeconds);
            Goster(liste, ozetler, uyarilar, zs);
            foreach (var d in gmTakip.Bak(ozetler, zs))
            {
                LogYaz(d.Metin);   // günlük, .log ve Excel "Olaylar" sayfası
                if (kayit != null) kayit.GmDegisti(d.Alan);
            }
            if (kayit != null)
            {
                var yerel = DateTime.Now;
                kayit.Tik(yerel, ozetler, uyarilar, Iz.Toplam, liste.Count);
                if (kayit.Bitti(yerel)) KayitBitir(Dil.T("süre doldu", "time is up", "Zeit abgelaufen"), true);
                else KayitDurumu(yerel);
            }
            lblSayac.Text = Iz.Toplam.ToString("N0", Dil.Kultur) + Dil.T(" mesaj", " messages", " Nachrichten") + "  ·  " + liste.Count + Dil.T(" PTP cihazı", " PTP devices", " PTP-Geräte");
            if (Mas != null)
            {
                lblMaster.Text = (Mas.Pasif
                    ? Dil.T("Pasif: ağda daha iyi bir master var, yayın durduruldu (BMCA).", "Passive: a better master is on the network, broadcasting paused (BMCA).", "Passiv: besserer Master im Netz, Senden pausiert (BMCA).")
                    : Dil.T("● Yayında: ", "● Broadcasting: ", "● Sendet: ") + Mas.ClockIdYazi) +
                    "   ·   " + Mas.Gonderilen.ToString("N0", Dil.Kultur) + Dil.T(" paket", " packets", " Pakete") + "   ·   " + Mas.Cevaplanan + " Delay_Resp";
                lblMaster.ForeColor = Mas.Pasif ? Turuncu : Kirmizi;
            }
        }

        void OzetBos()
        {
            lblOzet.Text = Dil.T("Grandmaster bilgisi burada görünür.", "Grandmaster information appears here.", "Grandmaster-Informationen erscheinen hier.");
            lblOzet.ForeColor = Tema.Ikincil;
            lblUyari.Text = "";
        }

        static string Hiz(double h) { return h <= 0 ? "—" : h < 10 ? h.ToString("0.0") : h.ToString("0"); }

        void Goster(List<PtpSaat> liste, List<AlanOzet> ozet, List<Uyari> uyarilar, DateTime simdi)
        {
            // Özet: alan başına en iyi master
            var sb = new StringBuilder();
            foreach (var oz in ozet.Take(2))
            {
                var e = oz.EnIyi;
                if (e == null || e.SonAnnounce == null) { sb.AppendLine(oz.Alan + "  ·  " + oz.Istemci + Dil.T(" istemci, master yok", " clients, no master", " Clients, kein Master")); continue; }
                var a = e.SonAnnounce;
                string uretici = CihazBilgi.Uretici(Ptp.Mac(a.GmId));
                sb.Append(oz.Alan + "  ·  " + oz.Profil + "  ·  GM " + a.GmId + (uretici != "" ? " (" + uretici + ")" : "") + "  ·  " + e.Ip);
                sb.AppendLine();
                if (a.Surum == 2)
                    sb.Append("     P1/P2 " + a.Oncelik1 + "/" + a.Oncelik2 + "  ·  Class " + Ptp.SinifYazi(a.Sinif) + "  ·  " + Dil.T("Doğruluk ", "Accuracy ", "Genauigkeit ") + Ptp.DogrulukYazi(a.Dogruluk) +
                              "  ·  " + Ptp.KaynakYazi(a.ZamanKaynagi));
                else
                    sb.Append("     Stratum " + a.V1Stratum + "  ·  " + a.V1Kimlik + (a.V1Tercih ? Dil.T("  ·  tercih edilen", "  ·  preferred", "  ·  bevorzugt") : ""));
                sb.Append("  ·  Sync " + Hiz(e.SyncHiz) + "/s" + (e.Surum == 2 ? "  ·  Announce " + Hiz(e.AnnounceHiz) + "/s" : "") + (e.IkiAdim ? Dil.T("  ·  iki adımlı", "  ·  two-step", "  ·  Two-Step") : Dil.T("  ·  tek adımlı", "  ·  one-step", "  ·  One-Step")) +
                          "  ·  " + oz.Istemci + Dil.T(" istemci", " clients", " Clients"));
                sb.AppendLine();
            }
            if (ozet.Count == 0) OzetBos();
            else { lblOzet.Text = sb.ToString().TrimEnd(); lblOzet.ForeColor = Metin; }

            var u = uyarilar.Take(2).ToList();
            lblUyari.Text = u.Count == 0
                ? (ozet.Any(x => x.Masterlar.Count > 0) ? Dil.T("✓ Sorun görünmüyor.", "✓ No problems detected.", "✓ Keine Probleme erkannt.") : "")
                : string.Join("\n", u.Select(x => (x.Seviye == 2 ? "✖ " : x.Seviye == 1 ? "⚠ " : "ℹ ") + x.Metin));
            lblUyari.ForeColor = u.Count == 0 ? Yesil : u[0].Seviye == 2 ? Kirmizi : u[0].Seviye == 1 ? Turuncu : Metin;

            // Liste: önce masterlar, sonra istemciler
            var enIyiler = new HashSet<string>(ozet.Where(x => x.EnIyi != null && x.Masterlar.Count > 0).Select(x => x.EnIyi.Anahtar));
            var cakisan = new HashSet<string>();
            foreach (var oz in ozet)
                if (oz.Masterlar.Select(x => x.SonAnnounce.GmId).Distinct().Count() > 1)
                    foreach (var m in oz.Masterlar) if (!enIyiler.Contains(m.Anahtar)) cakisan.Add(m.Anahtar);
            var sirali = liste.OrderBy(x => x.Master ? 0 : x.Istemci ? 1 : 2).ThenBy(x => x.Alan).ThenBy(x => x.Ip).ToList();
            lv.BeginUpdate();
            while (lv.Items.Count > sirali.Count) lv.Items.RemoveAt(lv.Items.Count - 1);
            for (int i = 0; i < sirali.Count; i++)
            {
                var s = sirali[i];
                var a = s.SonAnnounce;
                bool aktif = s.AktifMaster(simdi);
                string rol = s.BuPc ? Dil.T("Bu PC", "This PC", "Dieser PC") : s.Master ? (aktif ? "Master" : "Master ✖") : s.Istemci ? Dil.T("İstemci", "Client", "Client") : "?";
                var satir = new[]
                {
                    rol, s.AlanKisa, s.Ip, s.ClockId + (s.Port > 1 ? " /" + s.Port : ""), CihazBilgi.Uretici(Ptp.Mac(s.ClockId)),
                    a != null && a.Surum == 2 ? a.Oncelik1 + "/" + a.Oncelik2 : a != null ? "st " + a.V1Stratum : "",
                    a != null && a.Surum == 2 ? a.Sinif.ToString() : "",
                    a != null && a.Surum == 2 ? Ptp.DogrulukYazi(a.Dogruluk) : "",
                    s.Master ? Hiz(s.SyncHiz) : Hiz(s.DelayHiz),
                    s.Master && s.Surum == 2 ? Hiz(s.AnnounceHiz) : "",
                    s.Master && s.PtpFarkSn.HasValue && !s.BuPc ? (s.PtpZaman.HasValue && s.PtpZaman.Value.Year < 2000 ? "1970" : Degerlendirme.FarkYazi(s.PtpFarkSn.Value)) : "",
                    s.Master && s.JitterMs >= 0 ? s.JitterMs.ToString("0.00") + " ms" : ""
                };
                ListViewItem it;
                if (i < lv.Items.Count) { it = lv.Items[i]; for (int c = 0; c < satir.Length; c++) if (it.SubItems[c].Text != satir[c]) it.SubItems[c].Text = satir[c]; }
                else { it = new ListViewItem(satir); lv.Items.Add(it); }
                it.Tag = s.Anahtar;
                Color arka = cakisan.Contains(s.Anahtar) || (s.Master && !aktif) ? Tema.SatirDolu : enIyiler.Contains(s.Anahtar) ? Tema.SatirBos : Tema.Giris;
                if (it.BackColor != arka) it.BackColor = arka;
                if (it.ForeColor != Metin) it.ForeColor = Metin;
            }
            lv.EndUpdate();
        }

        // ---- Excel ----
        void ExceleAktar()
        {
            List<PtpSaat> liste = Iz != null ? Iz.Kopya() : new List<PtpSaat>();
            if (liste.Count == 0 && lv.Items.Count == 0) { lblAltDurum.Text = Dil.T("Liste boş.", "The list is empty.", "Die Liste ist leer."); return; }
            using (var d = new SaveFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", FileName = "PTP_" + DateTime.Now.ToString("yyyy-MM-dd_HHmm") + ".xlsx" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var satirlar = new List<string[]>(); var stiller = new List<int[]>();
                    int n = lv.Columns.Count;
                    var bas = new string[n]; bas[0] = Baslik + "  ·  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"); for (int i = 1; i < n; i++) bas[i] = "";
                    satirlar.Add(bas); stiller.Add(Enumerable.Repeat(1, n).ToArray());
                    satirlar.Add(lv.Columns.Cast<ColumnHeader>().Select(c => c.Text).ToArray()); stiller.Add(Enumerable.Repeat(2, n).ToArray());
                    foreach (ListViewItem it in lv.Items)
                    {
                        satirlar.Add(it.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(x => x.Text).ToArray());
                        int st = it.BackColor == Tema.SatirDolu ? 3 : it.BackColor == Tema.SatirBos ? 4 : 0;
                        stiller.Add(Enumerable.Repeat(st, n).ToArray());
                    }
                    Excel.XlsxYaz(d.FileName, satirlar, stiller, new double[] { 10, 18, 15, 26, 22, 8, 7, 11, 8, 8, 12, 10 }, 2, "PTP");
                    lblAltDurum.Text = Dil.T("Kaydedildi: ", "Saved: ", "Gespeichert: ") + d.FileName;
                }
                catch (Exception ex) { lblAltDurum.Text = ex.Message; }
            }
        }

        void Kapaniyor(object sender, FormClosingEventArgs e)
        {
            if (Demo) return;
            if (TepsiyeGider(e.CloseReason, tepsiAcik, Program.Yeniden, cikiliyor)) { e.Cancel = true; AyarlariKaydet(); TepsiyeKucult(); return; }
            kapaniyor = true;
            if (Iz != null) Durdur(Dil.T("Dinleme durduruldu.", "Listening stopped.", "Mithören gestoppt."), Metin);
            AyarlariKaydet();
        }

        // ---- Ayar dosyası ----
        void AyarlariYukle()
        {
            var a = new Dictionary<string, string>();
            try
            {
                if (File.Exists(AyarDosyasi))
                    foreach (var s in File.ReadAllLines(AyarDosyasi, Encoding.UTF8))
                    {
                        var p = s.Split(new[] { '|' }, 3);
                        if (p.Length == 3 && p[0] == "N") a[p[1]] = p[2];
                    }
            }
            catch { }
            Func<string, string, string> al = (k, d) => { string v; return a.TryGetValue(k, out v) ? v : d; };
            KartlariYukle(al("kart", ""));
            chkPaylas.Checked = al("paylas", "0") == "1";
            tepsiAcik = al("tepsi", "0") == "1"; acilisTepsi = al("acilisTepsi", "0") == "1";
            int pr; cmbProfil.SelectedIndex = int.TryParse(al("profil", "0"), out pr) && pr >= 0 && pr <= 2 ? pr : 0;
            int v2;
            if (int.TryParse(al("domain", ""), out v2) && v2 >= 0 && v2 <= 127) nudDomain.Value = v2;
            if (int.TryParse(al("p1", ""), out v2) && v2 >= 0 && v2 <= 255) nudP1.Value = v2;
            if (int.TryParse(al("p2", ""), out v2) && v2 >= 0 && v2 <= 255) nudP2.Value = v2;
            if (int.TryParse(al("class", ""), out v2) && v2 >= 6 && v2 <= 255) nudSinif.Value = v2;
            if (int.TryParse(al("kSure", ""), out v2) && KayitForm.Sureler.Contains(v2)) kSure = v2;
            if (int.TryParse(al("kAralik", ""), out v2) && KayitForm.Araliklar.Contains(v2)) kAralik = v2;
            kExcel = al("kExcel", "1") == "1"; kMetin = al("kMetin", "1") == "1"; kAc = al("kAc", "1") == "1";
            if (!kExcel && !kMetin) kExcel = kMetin = true;
            kKlasor = al("kKlasor", "");
        }

        void AyarlariKaydet()
        {
            if (Demo) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AyarDosyasi));
                File.WriteAllLines(AyarDosyasi, new[]
                {
                    "AYAR|dil|" + Dil.Kodlar[Dil.K], Tema.AyarSatiri(),
                    "N|kart|" + SeciliId(), "N|paylas|" + (chkPaylas.Checked ? "1" : "0"), "N|tepsi|" + (tepsiAcik ? "1" : "0"), "N|acilisTepsi|" + (acilisTepsi ? "1" : "0"), "N|profil|" + cmbProfil.SelectedIndex,
                    "N|domain|" + nudDomain.Value, "N|p1|" + nudP1.Value, "N|p2|" + nudP2.Value, "N|class|" + nudSinif.Value,
                    "N|kSure|" + kSure, "N|kAralik|" + kAralik, "N|kExcel|" + (kExcel ? "1" : "0"), "N|kMetin|" + (kMetin ? "1" : "0"), "N|kAc|" + (kAc ? "1" : "0"), "N|kKlasor|" + kKlasor
                }, Encoding.UTF8);
            }
            catch { }
        }

        // ---- Ekran görüntüsü için örnek veri ----
        void DemoDoldur()
        {
            cmbKart.Items.Clear(); cmbKart.Items.Add("Ethernet 2   (" + Dil.T("Kablolu, bağlı", "Wired, connected", "Kabel, verbunden") + ")  ·  192.168.10.20"); cmbKart.SelectedIndex = 0;
            lblKart.Text = "IP: 192.168.10.20 / 255.255.255.0   ·   MAC: 00:1B:21:3A:4C:5D";
            chkPaylas.Checked = true;
            cmbProfil.SelectedIndex = 1; nudDomain.Value = 127;
            btnBaslat.Text = Dil.T("■ Durdur", "■ Stop", "■ Stopp"); btnBaslat.BackColor = Kirmizi;
            btnMaster.Enabled = true;
            Durum(Dil.T("✓ Dinleniyor: ", "✓ Listening: ", "✓ Hört mit: ") + "192.168.10.20", Yesil);
            lblSayac.Text = "18.452" + Dil.T(" mesaj", " messages", " Nachrichten") + "  ·  9" + Dil.T(" PTP cihazı", " PTP devices", " PTP-Geräte");

            var t = Zaman.Simdi();
            var iz = new Izleyici();
            Func<string, byte[]> hex = s => Enumerable.Range(0, s.Length / 2).Select(i => Convert.ToByte(s.Substring(i * 2, 2), 16)).ToArray();
            Action<byte[], string, double> ver = (b, ip, ms) => iz.Isle(b, b.Length, new IPEndPoint(IPAddress.Parse(ip), 320), t.AddMilliseconds(ms));
            var gmA = hex("EC4670FFFE0A1B2C");
            for (int k = 0; k < 24; k++)
            {
                ver(Ptp.AnnounceYap(127, gmA, k, -2, 100, 6, 0x21, 0x4E5D, 128, 37, 0x20), "192.168.10.2", k * 250);
                ver(Ptp.SyncYap(127, gmA, k, -3), "192.168.10.2", k * 125);
                long tk = (t.AddMilliseconds(k * 125 + 1) - Zaman.Epoch).Ticks + 3800; // +0.38 ms
                ver(Ptp.FollowUpYap(127, gmA, k, -3, tk / 10000000 + 37, (tk % 10000000) * 100), "192.168.10.2", k * 125 + 1);
            }
            foreach (var c in new[] { "0090F9FFFE2201AA", "0090F9FFFE2201AB", "001DC1FFFE5A6B7C", "70B3D5FFFE0C0C01", "001B21FFFE3A4C5E" })
                for (int k = 0; k < 4; k++) ver(Ptp.Baslik(Ptp.DelayReq, 44, 127, false, hex(c), 1, k, 0x7F, 0), "192.168.10." + (40 + c[15] % 10), k * 1000);
            var dante = new byte[124]; dante[1] = 1; dante[3] = 1; Encoding.ASCII.GetBytes("_DFLT").CopyTo(dante, 4); dante[20] = 1;
            hex("001DC1AABB01").CopyTo(dante, 22); dante[29] = 1; hex("001DC1AABB01").CopyTo(dante, 54); dante[67] = 1; Encoding.ASCII.GetBytes("DFLT").CopyTo(dante, 68); dante[77] = 1; dante[83] = 0;
            for (int k = 0; k < 3; k++) { dante[31] = (byte)k; ver(dante, "192.168.10.61", k * 1000); }
            var liste = iz.Kopya();
            foreach (var s in liste) { s.Hizlar(1); if (s.Master) { s.SyncHiz = s.Surum == 1 ? 1 : 8; s.AnnounceHiz = s.Surum == 1 ? 0 : 4; s.JitterMs = s.Ip.EndsWith(".2") ? 0.21 : s.Surum == 1 ? 0.48 : -1; } else s.DelayHiz = 8; }
            var uyari = Degerlendirme.Uyarilar(liste, t.AddSeconds(3), 18452, 60);
            Goster(liste, Degerlendirme.Ozetler(liste, t.AddSeconds(3)), uyari, t.AddSeconds(3));
            txtLog.Text = "";
            LogYaz(Dil.T("Dinleme başladı (port paylaşımlı)", "Listening started (shared ports)", "Mithören gestartet (Ports geteilt)"));
            string o; while (iz.Olaylar.TryDequeue(out o)) LogYaz(o);
            KayitDugmesi(true, "■ 12:08");
            lblAltDurum.Text = "● " + Dil.T("Kayıt", "Log", "Protokoll") + "  12:08 / 1:00:00   ·   " + Path.Combine("Documents", "Technoscope", Dil.T("PTP Kayıtları", "PTP Logs", "PTP-Protokolle"));
        }

        // ---- Kayıt ----
        void KayitDugmesi(bool acik, string yazi)
        {
            btnKayit.Text = yazi;
            if (acik)
            {
                btnKayit.FlatStyle = FlatStyle.Flat; btnKayit.BackColor = Kirmizi; btnKayit.ForeColor = Color.White; btnKayit.Tag = "sabit";
                btnKayit.FlatAppearance.BorderSize = 0;
            }
            else
            {
                btnKayit.Tag = null;
                if (Tema.Koyu) { btnKayit.FlatStyle = FlatStyle.Flat; btnKayit.BackColor = Tema.Dugme; btnKayit.ForeColor = Metin; btnKayit.FlatAppearance.BorderSize = 1; btnKayit.FlatAppearance.BorderColor = Tema.Kenar; }
                else { btnKayit.FlatStyle = FlatStyle.System; btnKayit.UseVisualStyleBackColor = true; btnKayit.ForeColor = SystemColors.ControlText; }
            }
        }

        async void KayitTikla()
        {
            if (kayit != null) { KayitBitir(Dil.T("elle durduruldu", "stopped by user", "manuell gestoppt"), true); return; }
            using (var f = new KayitForm(kSure, kAralik, kExcel, kMetin, kAc, kKlasor, Iz != null))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                kSure = f.Sure; kAralik = f.Aralik; kExcel = f.chkExcel.Checked; kMetin = f.chkMetin.Checked; kAc = f.chkAc.Checked;
                kKlasor = string.Equals(f.txtKlasor.Text.Trim(), KayitForm.VarsayilanKlasor, StringComparison.OrdinalIgnoreCase) ? "" : f.txtKlasor.Text.Trim();
            }
            AyarlariKaydet();
            if (Iz == null) { await BaslatDurdurGorev(); if (Iz == null) return; }
            var k = new Kayitci
            {
                Sure = kSure > 0 ? TimeSpan.FromMinutes(kSure) : (TimeSpan?)null, AralikSn = kAralik, Excel = kExcel, Metin = kMetin,
                Klasor = kKlasor == "" ? KayitForm.VarsayilanKlasor : kKlasor,
                KartBilgi = (cmbKart.SelectedItem != null ? cmbKart.SelectedItem.ToString() : "") + (chkPaylas.Checked ? Dil.T(" · port paylaşımlı", " · shared ports", " · Ports geteilt") : "")
            };
            try { k.Baslat(DateTime.Now); }
            catch (Exception ex) { LogYaz(Dil.T("Kayıt başlatılamadı: ", "Could not start the log: ", "Protokoll konnte nicht starten: ") + ex.Message); return; }
            kayit = k;
            LogYaz(Dil.T("Kayıt başladı: ", "Log started: ", "Protokoll gestartet: ") + k.SureMetni + " · " + Dil.T("her ", "every ", "alle ") + k.AralikSn + " s · " + k.Klasor);
            KayitDurumu(DateTime.Now);
        }

        void KayitDurumu(DateTime simdi)
        {
            if (kayit == null) return;
            var g = kayit.Gecen(simdi);
            KayitDugmesi(true, "■ " + Kayitci.SureYazi(g));
            lblAltDurum.Text = "● " + Dil.T("Kayıt", "Log", "Protokoll") + "  " + Kayitci.SureYazi(g) + " / " + kayit.SureMetni + "   ·   " + kayit.Klasor;
        }

        // arkaPlan: Excel yazımı arayüzü dondurmasın (program kapanırken beklenir)
        async void KayitBitir(string neden, bool arkaPlan)
        {
            var k = kayit;
            if (k == null) return;
            kayit = null;
            var liste = Iz != null ? Iz.Kopya() : new List<PtpSaat>();
            long toplam = Iz != null ? Iz.Toplam : 0;
            var t = DateTime.Now;
            k.Olay(t, Dil.T("Kayıt bitti: ", "Log ended: ", "Protokoll beendet: ") + neden);
            KayitDugmesi(false, Dil.T("Yazılıyor…", "Writing…", "Schreibt…"));
            btnKayit.Enabled = false;
            List<string> dosyalar;
            if (arkaPlan) dosyalar = await Task.Run(() => k.Bitir(t, liste, toplam, neden));
            else dosyalar = k.Bitir(t, liste, toplam, neden);
            if (IsDisposed) return;
            btnKayit.Enabled = true;
            KayitDugmesi(false, Dil.T("● Kayıt…", "● Log…", "● Protokoll…"));
            LogYaz(Dil.T("Kayıt bitti (", "Log ended (", "Protokoll beendet (") + neden + ", " + Kayitci.SureYazi(t - k.Baslangic) + "): " + string.Join("  ·  ", dosyalar.Select(Path.GetFileName)));
            lblAltDurum.Text = Dil.T("Kayıt kaydedildi: ", "Log saved: ", "Protokoll gespeichert: ") + k.Klasor;
            var ilk = dosyalar.FirstOrDefault(File.Exists);
            if (kAc && ilk != null && !kapaniyor)
                try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + ilk + "\"") { UseShellExecute = true }); } catch { }
        }

        public void CizimeHazirla() { ActiveControl = lv; lv.SelectedItems.Clear(); Refresh(); Application.DoEvents(); }

        // ================= Sosyal medya ve iletişim =================
        internal static void Ac(string adres)
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + adres + "\"") { UseShellExecute = true }); }
            catch
            {
                try { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); } catch { }
            }
        }

        static Bitmap Simge(int tur)
        {
            int s = 26;
            var b = new Bitmap(s, s);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                if (tur == 0)
                {
                    using (var yol = Yuvarlak(new Rectangle(1, 5, s - 2, s - 10), 6)) g.FillPath(new SolidBrush(Color.FromArgb(255, 0, 0)), yol);
                    g.FillPolygon(Brushes.White, new[] { new PointF(10.5f, 9), new PointF(10.5f, 17), new PointF(17.5f, 13) });
                }
                else if (tur == 1)
                {
                    using (var yol = Yuvarlak(new Rectangle(1, 1, s - 2, s - 2), 7))
                    using (var fr = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, s), new Point(s, 0), Color.FromArgb(254, 218, 117), Color.FromArgb(150, 47, 191)))
                    {
                        fr.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
                        {
                            Colors = new[] { Color.FromArgb(254, 218, 117), Color.FromArgb(250, 126, 30), Color.FromArgb(214, 41, 118), Color.FromArgb(150, 47, 191) },
                            Positions = new[] { 0f, 0.3f, 0.6f, 1f }
                        };
                        g.FillPath(fr, yol);
                    }
                    using (var pen = new Pen(Color.White, 2f))
                    {
                        using (var yol = Yuvarlak(new Rectangle(6, 6, 14, 14), 4)) g.DrawPath(pen, yol);
                        g.DrawEllipse(pen, 9.5f, 9.5f, 7, 7);
                    }
                    g.FillEllipse(Brushes.White, 16.5f, 7.5f, 2.2f, 2.2f);
                }
                else
                {
                    g.FillEllipse(new SolidBrush(Color.FromArgb(24, 119, 242)), 1, 1, s - 2, s - 2);
                    using (var f = new Font("Arial", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        g.DrawString("f", f, Brushes.White, new RectangleF(1, 3, s, s), sf);
                    }
                }
            }
            return b;
        }

        static System.Drawing.Drawing2D.GraphicsPath Yuvarlak(Rectangle r, int y)
        {
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            int d = y * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }


        static string OnceDurdur { get { return Dil.T("Güncellemeden önce dinlemeyi ve Master modunu durdurun.", "Stop listening and Master mode before updating.", "Vor dem Aktualisieren bitte Mithören und Master-Modus stoppen."); } }

        void SosyalEkle(Panel header, int x0, Func<bool> mesgul)
        {
            var ipucu = new ToolTip();
            var liste = new[]
            {
                new { Tur = 0, Adres = YouTubeAdres, Yazi = Dil.T("YouTube'da abone ol", "Subscribe on YouTube", "Auf YouTube abonnieren") },
                new { Tur = 1, Adres = InstagramAdres, Yazi = Dil.T("Instagram'da takip et", "Follow on Instagram", "Auf Instagram folgen") },
                new { Tur = 2, Adres = FacebookAdres, Yazi = Dil.T("Facebook'ta takip et", "Follow on Facebook", "Auf Facebook folgen") },
            };
            int x = x0;
            foreach (var s in liste)
            {
                var pb = new PictureBox { Image = Simge(s.Tur), Location = new Point(x, 44), Size = new Size(26, 26), Cursor = Cursors.Hand, BackColor = Koyu };
                string adres = s.Adres;
                pb.Click += (o, e) => Ac(adres);
                ipucu.SetToolTip(pb, s.Yazi);
                header.Controls.Add(pb);
                x += 34;
            }
            var lnkMail = new LinkLabel { Text = Dil.T("İletişim", "Contact", "Kontakt"), AutoSize = true, Location = new Point(x0, 88), BackColor = Koyu, LinkColor = AcikMavi, ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9f) };
            lnkMail.LinkClicked += (o, e) => MailAc();
            ipucu.SetToolTip(lnkMail, MailAdres);
            header.Controls.Add(lnkMail);
            var lnkGit = new LinkLabel { Text = "GitHub", AutoSize = true, Location = new Point(x0 + 54, 88), BackColor = Koyu, LinkColor = AcikMavi, ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9f) };
            lnkGit.LinkClicked += (o, e) => Ac(GitHubAdres);
            ipucu.SetToolTip(lnkGit, Dil.T("Yeni sürümler", "New versions", "Neue Versionen"));
            header.Controls.Add(lnkGit);
            lnkGit.Left = lnkMail.Right + 4;
            var lnkGuncelle = new LinkLabel { Text = Dil.T("Güncellemeleri denetle", "Check for updates", "Nach Updates suchen"), AutoSize = true, Location = new Point(x0, 88), BackColor = Koyu, LinkColor = AcikMavi, ActiveLinkColor = Color.White, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9f) };
            lnkGuncelle.LinkClicked += (o, e) => Guncelleme.Denetle(this, lnkGuncelle, mesgul, Baslik, OnceDurdur);
            header.Controls.Add(lnkGuncelle);
            lnkGuncelle.Left = x0 - lnkGuncelle.PreferredWidth - 14;
        }

        void MailAc()
        {
            string surum = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            string konu = Dil.T("Technoscope PTP Monitor – Soru / Öneri", "Technoscope PTP Monitor – Question / Feedback", "Technoscope PTP Monitor – Frage / Feedback");
            string govde = Dil.T("Merhaba,\n\n\n\n", "Hello,\n\n\n\n", "Hallo,\n\n\n\n") +
                           "---\n" + Dil.T("Program sürümü: ", "Program version: ", "Programmversion: ") + surum +
                           "\nWindows: " + Environment.OSVersion.Version;
            try { Clipboard.SetText(MailAdres); } catch { }
            Ac("mailto:" + MailAdres + "?subject=" + Uri.EscapeDataString(konu) + "&body=" + Uri.EscapeDataString(govde.Replace("\n", "\r\n")));
            lblAltDurum.Text = Dil.T("Mail adresi kopyalandı: ", "Email address copied: ", "E-Mail-Adresse kopiert: ") + MailAdres;
        }
    }
}
