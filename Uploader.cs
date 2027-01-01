// Technoscope Uploader
// by Kamil Özgen · Technoscope — MIT License
// Videoları YouTube, Facebook ve Instagram'a yükler ve ileri tarihe planlar (Windows, .NET Framework 4.x)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Technoscope Uploader")]
[assembly: AssemblyProduct("Technoscope Uploader")]
[assembly: AssemblyCompany("Kamil Özgen · Technoscope")]
[assembly: AssemblyCopyright("© 2026 Kamil Özgen · Technoscope")]
[assembly: AssemblyDescription("YouTube, Facebook ve Instagram video yükleyici")]
[assembly: AssemblyVersion("21.0.0.0")]
[assembly: AssemblyFileVersion("21.0.0.0")]

namespace Technoscope
{
    // ================= Tek kopya =================
    static class TekKopya
    {
        const string Ad = "TechnoscopeUploader.Goster";
        static EventWaitHandle olay;
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        // false: program zaten açık (o pencere öne çağrılır). bekle: güncellemede eski program kapanana kadar (ms)
        public static bool Al(int bekle)
        {
            for (var son = DateTime.UtcNow.AddMilliseconds(bekle); ; Thread.Sleep(250))
            {
                bool yeni;
                var h = new EventWaitHandle(false, EventResetMode.AutoReset, Ad, out yeni);
                if (yeni) { olay = h; return true; }
                if (DateTime.UtcNow >= son)
                {
                    try { AllowSetForegroundWindow(-1); } catch { }
                    h.Set(); h.Close();
                    return bekle > 0;
                }
                h.Close();
            }
        }
        public static bool Cagrildi() { return olay != null && olay.WaitOne(0); }
    }

    // ================= Windows ile başlat =================
    static class WindowsBaslat
    {
        const string Anahtar = @"Software\Microsoft\Windows\CurrentVersion\Run", Ad = "Technoscope Uploader";
        public const string Arg = "--acilis";

        static string Deger()
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Anahtar)) return k == null ? null : k.GetValue(Ad) as string; }
            catch { return null; }
        }
        public static bool Acik { get { return Deger() != null; } }
        public static void Ayarla(bool ac)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Anahtar))
                if (ac) k.SetValue(Ad, "\"" + Application.ExecutablePath + "\" " + Arg);
                else k.DeleteValue(Ad, false);
        }
        // Güncelleme exe'nin adını değiştirir: kayıt eski dosyayı gösteriyorsa bu exe'ye çevrilir
        public static void Duzelt(string eski)
        {
            try
            {
                var d = Deger(); if (d == null) return;
                var yol = d.Split('"').Length > 1 ? d.Split('"')[1] : d;
                if (!File.Exists(yol) || eski != null && string.Equals(yol, eski, StringComparison.OrdinalIgnoreCase)) Ayarla(true);
            }
            catch { }
        }
    }

    static class Program
    {
        public static bool Yeniden, Acilista, Buyuk;
        public static Rectangle Yer;
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return Test.Calistir(args.Length > 1 ? args[1] : "selftest.txt");
            if (args.Length > 0 && args[0] == "--ekran") return EkranGoruntusu(args);
            Acilista = args.Contains(WindowsBaslat.Arg);
            if (!TekKopya.Al(args.Contains("--eskisini-sil") ? 15000 : 0)) return 0;
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Guncelleme.EskiyiSil();
            var depo = new Depo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TechnoscopeUploader"));
            var gonderici = new Gonderici(depo);
            gonderici.Baslat();
            do
            {
                Yeniden = false;
                TemaYukle(depo);
                Application.Run(new AnaForm(depo, gonderici));
                Acilista = false;
            } while (Yeniden);
            depo.Kaydet();
            return 0;
        }

        static void TemaYukle(Depo d)
        {
            Tema.Yukle("");   // Windows'un teması
            if (d.Ayar.Tema != "") Tema.Koyu = d.Ayar.Tema == "koyu";
        }

        // Örnek verili ekran görüntüsü:  --ekran dosya.png acik|koyu [sekme 0-3]
        static int EkranGoruntusu(string[] a)
        {
            try
            {
                Tema.Koyu = a.Length > 2 && a[2] == "koyu";
                int sekme = 0; if (a.Length > 3) int.TryParse(a[3], out sekme);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var d = new Depo(Path.Combine(Path.GetTempPath(), "uploader-ekran-" + Guid.NewGuid().ToString("N")));
                var y = DateTime.Today.AddDays(2).AddHours(18);
                d.Videolar.Add(new Video { Dosya = "Bolum 12 - IP yayin.mp4", Baslik = "IP yayıncılık nedir?", Aciklama = "ST 2110 ile stüdyoda görüntü, ses ve veri ağ üzerinden taşınır.", Zaman = y, Yt = true, Fb = true, Ig = true });
                d.Videolar[0].Isler[0] = new Is { Durum = Durum.Tamam, Not = "Planlandı" };
                d.Videolar[0].Isler[1] = new Is { Durum = Durum.Yukleniyor, Yuzde = 46 };
                d.Videolar[0].Isler[2] = new Is { Durum = Durum.Sirada };
                d.Videolar.Add(new Video { Dosya = "Kisa video.mp4", Baslik = "PTP kısaca", Zaman = y.AddDays(3), Yt = true });
                foreach (var v in d.Videolar) v.Preset = d.Ayar.Preset;
                d.Ayar.YtYenileme = "x"; d.Ayar.YtKanal = "Technoscope";
                d.Ayar.Sayfalar["1"] = new SayfaBilgi { Ad = "Technoscope", IgId = "2", IgAd = "technoscope_tv" }; d.Ayar.Sayfalar["3"] = new SayfaBilgi { Ad = "Technoscope Deutsch" };
                d.SayfaSekmeleriniKur(new List<string> { "1", "3" });
                AnaForm.Demo = true;
                using (var f = new AnaForm(d, new Gonderici(d)) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), ShowInTaskbar = false })
                {
                    f.Show();
                    f.Ornek(sekme);
                    for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(20); }
                    using (var tum = new Bitmap(f.Width, f.Height))
                    {
                        f.DrawToBitmap(tum, new Rectangle(Point.Empty, f.Size));
                        var ic = f.PointToScreen(Point.Empty);
                        using (var b = tum.Clone(new Rectangle(new Point(ic.X - f.Left, ic.Y - f.Top), f.ClientSize), tum.PixelFormat))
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
    partial class AnaForm : Form
    {
        public static bool Demo;
        const string Baslik = "Uploader";
        static Color Koyu { get { return Tema.Baslik; } }
        static readonly Color AcikMavi = Color.FromArgb(150, 200, 255);
        static Color Metin { get { return Tema.Metin; } }

        readonly Depo depo; readonly Gonderici gonderici;
        Button[] sekmeDugme; Panel[] sekme;
        Panel sekmeSatiri; string sonSekme; int sonTik;
        ListView liste;
        TextBox txtBaslik, txtAciklama; DateTimePicker dtTarih, dtSaat; CheckBox chkYt, chkFb, chkIg; ComboBox cmbListe; Label lblNot; Button btnTarih, btnDurdur;
        Button btnGonder; ProgressBar cubuk; Label lblAltDurum;
        Label lblYt, lblFb, lblIg; CheckBox chkCocuk;
        TextBox txtApp, txtGizli, txtJeton;
        CheckBox chkTepsi, chkBaslat, chkSaat; NotifyIcon tepsi, haber; bool cikiliyor, yukleniyor, soruyor;
        static List<string[]> listeler = new List<string[]>();
        System.Windows.Forms.Timer zamanlayici;
        volatile bool degisti, iptal;
        readonly List<string> haberler = new List<string>();
        Action degistiOlay; Action<Video, int> bittiOlay;

        public AnaForm(Depo d, Gonderici g)
        {
            depo = d; gonderici = g;
            yukleniyor = true;
            Text = Baslik;
            Font = new Font("Segoe UI", 9.5f);
            SuspendLayout();   // yüksek DPI'da her şey birlikte büyüsün
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(960, 700);
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---- Başlık ----
            var header = new Panel { Location = new Point(0, 0), Size = new Size(960, 118), BackColor = Koyu, Tag = "baslik" };
            Controls.Add(header);
            var pic = new PictureBox { Location = new Point(16, 11), Size = new Size(96, 96), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Koyu };
            try { var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"); if (s != null) pic.Image = Image.FromStream(s); } catch { }
            header.Controls.Add(pic);
            header.Controls.Add(Tema.Dugmesi(new Point(876, 12), () =>
            {
                depo.Ayar.Tema = Tema.Koyu ? "koyu" : "acik";
                depo.Kaydet();
                YenidenAc();
            }));
            var btnYardim = new Button { Text = "?", Location = new Point(914, 12), Size = new Size(30, 24), Tag = "sabit", FlatStyle = FlatStyle.Flat, BackColor = Koyu, ForeColor = Color.White, Cursor = Cursors.Hand, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), TabStop = false };
            btnYardim.FlatAppearance.BorderColor = Color.FromArgb(70, 90, 120);
            new ToolTip().SetToolTip(btnYardim, "Kılavuz (F1)");
            btnYardim.Click += (o, e) => Kilavuz();
            header.Controls.Add(btnYardim);
            KeyPreview = true;
            KeyDown += (o, e) => { if (e.KeyCode == Keys.F1) { e.Handled = true; Kilavuz(); } };
            SosyalEkle(header, 846);
            header.Controls.Add(new Label { Text = "Uploader", Location = new Point(126, 22), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 20f), BackColor = Koyu });
            header.Controls.Add(new Label { Text = "YouTube, Facebook ve Instagram video yükleyici", Location = new Point(129, 64), AutoSize = true, ForeColor = AcikMavi, Font = new Font("Segoe UI", 10.5f), BackColor = Koyu });
            var lblBy = new Label { Text = "by Kamil Özgen  ·  Technoscope  ·  v" + Assembly.GetExecutingAssembly().GetName().Version.ToString(2), Location = new Point(129, 86), AutoSize = true, ForeColor = Color.FromArgb(120, 140, 170), Font = new Font("Segoe UI", 9f), BackColor = Koyu };
            header.Controls.Add(lblBy);
            if (!Demo) Guncelleme.Bagla(this, lblBy, () => gonderici.Calisiyor, Baslik, "Güncellemeden önce yüklemenin bitmesini bekleyin.");

            // ---- Sekmeler ----
            string[] adlar = { "Videolar", "YouTube", "Facebook", "Instagram" };
            sekmeDugme = new Button[4]; sekme = new Panel[4];
            for (int i = 0; i < 4; i++)
            {
                int no = i;
                var b = new Button { Text = adlar[i], Location = new Point(12 + i * 236, 126), Size = new Size(228, 32), FlatStyle = FlatStyle.Flat, Tag = "sabit", Cursor = Cursors.Hand, Font = new Font("Segoe UI Semibold", 9.5f) };
                b.Click += (o, e) => SekmeSec(no);
                Controls.Add(b); sekmeDugme[i] = b;
                var p = new Panel { Location = new Point(12, 162), Size = new Size(936, 444), Visible = i == 0 };
                Controls.Add(p); sekme[i] = p;
            }
            VideoSekmesi(sekme[0]);
            YouTubeSekmesi(sekme[1]);
            FacebookSekmesi(sekme[2]);
            InstagramSekmesi(sekme[3]);

            // ---- Alt bölüm ----
            lblAltDurum = new Label { Location = new Point(16, 612), Size = new Size(928, 20), AutoEllipsis = true };
            Controls.Add(lblAltDurum);
            var a = depo.Ayar;
            chkTepsi = new CheckBox { Text = "Çarpıya basınca kapanmasın, saatin yanında çalışsın", Location = new Point(14, 634), AutoSize = true, Checked = a.Tepsi };
            chkTepsi.CheckedChanged += (o, e) => { a.Tepsi = chkTepsi.Checked; depo.Kaydet(); };
            chkBaslat = new CheckBox { Text = "Windows ile başlat", Location = new Point(14, 656), AutoSize = true, Checked = !Demo && WindowsBaslat.Acik };
            chkBaslat.CheckedChanged += (o, e) =>
            {
                if (yukleniyor) return;
                try { WindowsBaslat.Ayarla(chkBaslat.Checked); }
                catch (Exception ex) { AltDurum("Ayarlanamadı: " + ex.Message, Tema.Turuncu); }
            };
            chkSaat = new CheckBox { Text = "Windows açılışında saatin yanında başlasın", Location = new Point(14, 678), AutoSize = true, Checked = a.SaatYaninda };
            chkSaat.CheckedChanged += (o, e) => { a.SaatYaninda = chkSaat.Checked; depo.Kaydet(); };
            Controls.AddRange(new Control[] { chkTepsi, chkBaslat, chkSaat });
            var btnKisayol = Dugme("Masaüstüne Kısayol Oluştur", 614, 656, 214, () => Kisayol.Olustur(this, Baslik));
            var btnKapat = Dugme("Kapat", 844, 656, 104, () => { cikiliyor = true; Close(); });
            Controls.Add(btnKisayol); Controls.Add(btnKapat);

            Tema.Uygula(this);
            SekmeSec(0);
            Durumlar();
            ListeyiDoldur();
            SeciliyiGoster();
            yukleniyor = false;
            ResumeLayout(false);
            PerformLayout();
            Buyutulebilir(header);
            Durumlar();   // sütun genişlikleri ekran ölçeğine göre
            SekmeleriCiz();

            degistiOlay = () => degisti = true;
            bittiOlay = (v, p) =>
            {
                var s = v.Isler[p];
                lock (haberler) haberler.Add(depo.Ad(p, s.Sayfa) + ": " + Path.GetFileName(v.Dosya) + " — " + (s.Durum == Durum.Tamam || s.Durum == Durum.Sirada ? s.Not : "hata: " + s.Not));
            };
            gonderici.Degisti += degistiOlay; gonderici.Bitti += bittiOlay;
            zamanlayici = new System.Windows.Forms.Timer { Interval = 400 };
            zamanlayici.Tick += (o, e) => Tik();
            zamanlayici.Start();

            FormClosing += Kapaniyor;
            FormClosed += (o, e) => { iptal = true; zamanlayici.Stop(); gonderici.Degisti -= degistiOlay; gonderici.Bitti -= bittiOlay; TepsiKaldir(); if (haber != null) { haber.Dispose(); haber = null; } };
            Shown += (o, e) => { if (Program.Acilista && depo.Ayar.SaatYaninda) BeginInvoke((Action)TepsiyeKucult); };
        }

        static Button Dugme(string yazi, int x, int y, int en, Action is_, bool mavi = false)
        {
            var b = new Button { Text = yazi, Location = new Point(x, y), Size = new Size(en, 30), FlatStyle = FlatStyle.System };
            if (mavi) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Tema.Mavi; b.ForeColor = Color.White; b.Tag = "sabit"; b.FlatAppearance.BorderSize = 0; b.Font = new Font("Segoe UI Semibold", 10.5f); }
            b.Click += (o, e) => is_();
            return b;
        }
        static Label Yazi(Control p, string t, int x, int y, int en = 0, int boy = 20)
        {
            var l = new Label { Text = t, Location = new Point(x, y) };
            if (en == 0) l.AutoSize = true; else l.Size = new Size(en, boy);
            p.Controls.Add(l);
            return l;
        }

        void SekmeSec(int no)
        {
            for (int i = 0; i < 4; i++)
            {
                sekme[i].Visible = i == no;
                sekmeDugme[i].BackColor = i == no ? Tema.Mavi : Tema.Dugme;
                sekmeDugme[i].ForeColor = i == no ? Color.White : Metin;
                sekmeDugme[i].FlatAppearance.BorderColor = i == no ? Tema.Mavi : Tema.Kenar;
            }
        }

        public void Ornek(int no) { SekmeSec(no); if (liste.Items.Count > 1) { liste.SelectedItems.Clear(); liste.Items[0].Selected = true; SeciliyiGoster(); } }

        void AltDurum(string s, Color renk) { if (lblAltDurum == null) return; lblAltDurum.ForeColor = renk; lblAltDurum.Text = s; }
        void Uyar(string s) { MessageBox.Show(this, s, Baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        bool Sor(string s) { return MessageBox.Show(this, s, Baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes; }

        // İnternet işi arka planda; pencere donmaz
        void ArkaPlan(string yazi, Action is_, Action sonra)
        {
            AltDurum(yazi, Metin);
            new Thread(() =>
            {
                Exception hata = null;
                try { is_(); } catch (Exception ex) { hata = ex; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (hata != null) { AltDurum(hata.Message, Tema.Kirmizi); Uyar(hata.Message); }
                        else { AltDurum("", Metin); sonra(); }
                    }));
                }
                catch { }
            }) { IsBackground = true }.Start();
        }

        // ================= Videolar =================
        void VideoSekmesi(Panel p)
        {
            p.Controls.Add(Dugme("Video Ekle", 0, 2, 104, VideoEkle));
            p.Controls.Add(Dugme("Klasör Ekle", 110, 2, 104, KlasorEkle));
            p.Controls.Add(Dugme("Listeden Çıkar", 220, 2, 118, Cikar));
            sekmeSatiri = new Panel { Location = new Point(0, 38), Size = new Size(556, 28) };
            p.Controls.Add(sekmeSatiri);
            liste = new ListView { Location = new Point(0, 70), Size = new Size(556, 332), View = View.Details, FullRowSelect = true, MultiSelect = true, HideSelection = false, ShowItemToolTips = true };
            liste.Columns.Add("Video", 190); liste.Columns.Add("Yayın Tarihi", 96);
            foreach (var n in Sutunlar) liste.Columns.Add(depo.Ad(n), 85);
            liste.ColumnClick += (o, e) => { if (e.Column <= 1) Sirala(e.Column); };
            liste.KeyDown += (o, e) => { if (e.Control && e.KeyCode == Keys.A) { foreach (ListViewItem it in liste.Items) it.Selected = true; e.Handled = e.SuppressKeyPress = true; } };
            liste.SelectedIndexChanged += (o, e) => SeciliyiGoster();
            p.Controls.Add(liste);
            p.Controls.Add(Dugme("Word'den Açıklama Al", 0, 410, 180, () => Aktar(false)));
            p.Controls.Add(Dugme("Excel'den Tarih Al", 186, 410, 170, () => Aktar(true)));
            p.Controls.Add(Dugme("Yüklüleri Kontrol Et", 364, 410, 192, YukluleriKontrolEt));

            int x = 570;
            Yazi(p, "Başlık", x, 8);
            txtBaslik = new TextBox { Location = new Point(x, 28), Size = new Size(364, 26) };
            txtBaslik.TextChanged += (o, e) => Yazildi(v => v.Baslik = txtBaslik.Text);
            Yazi(p, "Açıklama", x, 60);
            txtAciklama = new TextBox { Location = new Point(x, 80), Size = new Size(364, 90), Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, MaxLength = 20000 };
            txtAciklama.TextChanged += (o, e) => Yazildi(v => v.Aciklama = txtAciklama.Text.Replace("\r\n", "\n"));
            Yazi(p, "Yayın tarihi (kutuyu işaretleyin)", x, 178);
            dtTarih = new DateTimePicker { Location = new Point(x, 198), Size = new Size(240, 26), Format = DateTimePickerFormat.Long, ShowCheckBox = true };
            Yazi(p, "Saat", x + 256, 178);
            dtSaat = new DateTimePicker { Location = new Point(x + 256, 198), Size = new Size(108, 26), Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Value = DateTime.Today.AddHours(12) };
            EventHandler zaman = (o, e) => Yazildi(v => v.Zaman = (dtTarih.Checked ? dtTarih.Value.Date : Video.TarihYok) + new TimeSpan(dtSaat.Value.Hour, dtSaat.Value.Minute, 0));
            dtTarih.ValueChanged += zaman; dtSaat.ValueChanged += zaman;
            chkYt = new CheckBox { Text = "YouTube", Location = new Point(x, 232), AutoSize = true };
            chkIg = new CheckBox { Text = "Instagram", Location = new Point(x + 120, 232), AutoSize = true };
            btnTarih = Dugme("Tarihi Güncelle", x + 246, 230, 118, TarihiGuncelle);
            btnTarih.Visible = false;
            chkFb = new CheckBox { Text = "Facebook", Location = new Point(x, 254), Size = new Size(364, 22), AutoEllipsis = true, UseMnemonic = false };
            chkYt.CheckedChanged += (o, e) => KutuDegisti(chkYt, 0);
            chkFb.CheckedChanged += (o, e) => KutuDegisti(chkFb, 1);
            chkIg.CheckedChanged += (o, e) => KutuDegisti(chkIg, 2);
            Yazi(p, "YouTube oynatma listesi", x, 302);
            cmbListe = new ComboBox { Location = new Point(x, 322), Size = new Size(272, 26), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbListe.SelectedIndexChanged += (o, e) => ListeSecildi();
            p.Controls.Add(Dugme("Yenile", x + 278, 320, 86, ListeleriAl));
            lblNot = Yazi(p, "", x, 354, 364, 48);
            btnGonder = Dugme("Seçilenleri Gönder", x, 404, 364, GonderTiklandi, true);
            btnGonder.Height = 38;
            cubuk = new ProgressBar { Location = new Point(350, 662), Size = new Size(250, 18), Visible = false };
            Controls.Add(cubuk);
            btnDurdur = Dugme("Yüklemeyi Durdur", 366, 634, 200, () => { gonderici.Durdur(); foreach (ListViewItem it in liste.Items) Satir(it); SeciliyiGoster(); btnDurdur.Visible = false; AltDurum("Yükleme durduruldu, sıradakiler iptal edildi.", Tema.Turuncu); });
            btnDurdur.Height = 27; btnDurdur.Visible = false;
            Controls.Add(btnDurdur);
            p.Controls.AddRange(new Control[] { txtBaslik, txtAciklama, dtTarih, dtSaat, chkYt, chkIg, chkFb, cmbListe, btnGonder, btnTarih });
        }

        static void Vazgec(Video v, int p) { var s = v.Isler[p]; if (s.Durum == Durum.Sirada || s.Durum == Durum.Hata || s.Durum == Durum.Kacti) v.Isler[p] = new Is(); }

        List<Video> Secililer() { return liste.SelectedItems.Cast<ListViewItem>().Select(i => (Video)i.Tag).ToList(); }
        Video Secili { get { return liste.SelectedItems.Count == 1 ? (Video)liste.SelectedItems[0].Tag : null; } }

        void Yazildi(Action<Video> yaz)
        {
            var v = Secili;
            if (yukleniyor || v == null) return;
            lock (depo.Kilit) yaz(v);
            depo.Kaydet();
            Satir(liste.SelectedItems[0]);
        }

        static void Yaz(Video v, int p, bool deger)
        {
            if (p == 0) v.Yt = deger; else if (p == 1) v.Fb = deger; else v.Ig = deger;
            if (!deger) Vazgec(v, p);
        }

        // Birden çok video seçiliyse kutu hepsine uygulanır
        void KutuDegisti(CheckBox c, int p)
        {
            if (yukleniyor) return;
            if ("karma".Equals(c.Tag)) { c.Tag = null; if (!c.Checked) { c.Checked = true; return; } }
            var l = Secililer();
            if (l.Count == 0) return;
            lock (depo.Kilit)
                foreach (var v in l)
                    if (v.Isler[p].Durum != Durum.Yukleniyor && v.Isler[p].Durum != Durum.Tamam) Yaz(v, p, c.Checked);
            depo.Kaydet();
            foreach (ListViewItem it in liste.SelectedItems) Satir(it);
        }

        void ListeSecildi()
        {
            if (yukleniyor) return;
            int i = cmbListe.SelectedIndex;
            if (i < 0 || i > listeler.Count) return;
            lock (depo.Kilit)
                foreach (var v in Secililer())
                    if (v.Isler[0].Durum != Durum.Yukleniyor && v.Isler[0].Durum != Durum.Tamam) v.ListeId = i == 0 ? "" : listeler[i - 1][0];
            depo.Kaydet();
        }

        void SeciliyiGoster()
        {
            var v = Secili;
            bool onceki = yukleniyor; yukleniyor = true;
            txtBaslik.Text = v == null ? "" : v.Baslik;
            txtAciklama.Text = v == null ? "" : v.Aciklama.Replace("\n", "\r\n");
            bool tarihli = v != null && v.TarihVar;
            dtTarih.Value = tarihli ? v.Zaman : DateTime.Today.AddDays(1); dtTarih.Checked = tarihli;
            dtSaat.Value = DateTime.Today + (v != null && (v.TarihVar || v.Zaman.TimeOfDay != TimeSpan.Zero) ? v.Zaman.TimeOfDay : TimeSpan.FromHours(12));
            chkYt.Checked = v != null && v.Yt; chkFb.Checked = v != null && v.Fb; chkIg.Checked = v != null && v.Ig;
            cmbListe.Items.Clear();
            cmbListe.Items.Add("(listeye ekleme)");
            foreach (var l in listeler) cmbListe.Items.Add(l[1]);
            int i = v == null || v.ListeId == "" ? 0 : listeler.FindIndex(l => l[0] == v.ListeId) + 1;
            if (i == 0 && v != null && v.ListeId != "") i = cmbListe.Items.Add("(kayıtlı liste — Yenile'ye basın)");
            cmbListe.SelectedIndex = i;
            bool acik = v != null && !v.Kilitli;
            foreach (var c in new Control[] { txtBaslik, txtAciklama, dtTarih, dtSaat, cmbListe }) c.Enabled = acik;
            // Yüklenmiş videoda yalnız tarih ve saat değiştirilebilir
            if (v != null && (TarihiDegisebilir(v) || v.Isler.Any(s => s.Durum == Durum.Belirsiz) && !v.Isler.Any(s => s.Durum == Durum.Yukleniyor))) dtTarih.Enabled = dtSaat.Enabled = true;
            btnTarih.Visible = Secililer().Any(TarihiDegisebilir);
            var kutular = new[] { chkYt, chkFb, chkIg };
            var secili = Secililer();
            for (int k = 0; k < Video.Adet; k++)
            {
                kutular[k].Tag = null;
                kutular[k].Enabled = secili.Any(x => x.Isler[k].Durum != Durum.Yukleniyor && x.Isler[k].Durum != Durum.Tamam);
                if (secili.Count > 1)
                {
                    int n = secili.Count(x => x.Secili(k));
                    kutular[k].CheckState = n == 0 ? CheckState.Unchecked : n == secili.Count ? CheckState.Checked : CheckState.Indeterminate;
                    if (n > 0 && n < secili.Count) kutular[k].Tag = "karma";
                }
            }
            if (secili.Count > 1)
            {
                // Oynatma listesi ortaksa göster, değilse boş
                var ortak = secili.Select(x => x.ListeId).Distinct().ToList();
                int j = ortak.Count == 1 && ortak[0] != "" ? listeler.FindIndex(l => l[0] == ortak[0]) : -1;
                cmbListe.SelectedIndex = ortak.Count == 1 && ortak[0] == "" ? 0 : j >= 0 ? j + 1 : -1;
                cmbListe.Enabled = secili.Any(x => x.Isler[0].Durum != Durum.Yukleniyor && x.Isler[0].Durum != Durum.Tamam);
            }
            NotYaz(v);
            yukleniyor = onceki;
        }

        static readonly int[] PlanliPlatformlar = { 0, 1 };   // Instagram'da planlama yok
        static bool TarihiDegisebilir(Video v)
        {
            return PlanliPlatformlar.Any(p => v.Isler[p].Durum == Durum.Tamam && !string.IsNullOrEmpty(v.Isler[p].VideoId)) && !v.Isler.Any(s => s.Durum == Durum.Yukleniyor);
        }

        void TarihiGuncelle()
        {
            var videolar = Secililer().Where(TarihiDegisebilir).ToList();
            if (videolar.Count == 0) return;
            if (videolar.Any(v => !v.TarihVar || v.Zaman < DateTime.Now.AddMinutes(11))) { Uyar("Yayın tarihi en az 11 dakika ileride olmalı."); return; }
            if (!Sor(videolar.Count + " videonun tarihi YouTube ve Facebook'ta güncellensin mi?")) return;
            var a = depo.Ayar;
            var sonuc = new List<string>();
            ArkaPlan("Tarih güncelleniyor…", () =>
            {
                foreach (var v in videolar)
                    foreach (var p in PlanliPlatformlar)
                    {
                        var s = v.Isler[p];
                        if (s.Durum != Durum.Tamam || string.IsNullOrEmpty(s.VideoId)) continue;
                        string ad = Path.GetFileName(v.Dosya) + " — " + depo.Ad(p) + ": ";
                        try
                        {
                            if (p == 0) YouTube.TarihGuncelle(a, s.VideoId, v.Zaman);
                            else
                            {
                                var b = s.Sayfa == "" ? null : depo.Sayfa(s.Sayfa);
                                Meta.TarihGuncelle(s.VideoId, b != null ? b.Jeton : a.FbSayfaJeton, v.Zaman);
                            }
                            s.Yayin = v.Zaman;
                            s.Not = "Tarih güncellendi: " + v.Zaman.ToString("dd.MM.yyyy HH:mm");
                            sonuc.Add("✓ " + ad + v.Zaman.ToString("dd.MM.yyyy HH:mm"));
                        }
                        catch (Exception ex) { sonuc.Add("✗ " + ad + ex.Message); }
                    }
            }, () =>
            {
                depo.Kaydet();
                foreach (ListViewItem it in liste.Items) Satir(it);
                SeciliyiGoster();
                Uyar(string.Join("\n", sonuc));
            });
        }

        void NotYaz(Video v)
        {
            if (v == null) { lblNot.Text = liste.Items.Count == 0 ? "\"Video Ekle\" ya da \"Klasör Ekle\" ile başlayın." : liste.SelectedItems.Count > 1 ? liste.SelectedItems.Count + " video seçili: kutular ve oynatma listesi hepsine uygulanır." : "Bir video seçin."; return; }
            var n = new List<string>();
            for (int p = 0; p < Video.Adet; p++) {
                var s = v.Isler[p];
                // Tarih değiştirildiyse bekleme tarihi de değişir
                var not = s.Durum == Durum.Sirada && s.Not.StartsWith("Sırada:") ? Gonderici.BeklemeYazisi(v) : s.Not;
                if (not != "") n.Add(depo.Ad(p) + ": " + not);
            }
            lblNot.Text = string.Join("\n", n);
            new ToolTip().SetToolTip(lblNot, lblNot.Text);
        }

        static string DurumYazisi(Video v, int p)
        {
            var s = v.Isler[p];
            switch (s.Durum)
            {
                case Durum.Sirada: return "Sırada";
                case Durum.Yukleniyor: return "%" + s.Yuzde;
                case Durum.Tamam: return s.Yayin == null ? "✓ Tamam" : "✓ " + s.Yayin.Value.ToString("dd.MM HH:mm");
                case Durum.Hata: return "Hata";
                case Durum.Kacti: return "Saati geçti";
                case Durum.Belirsiz: return "Kontrol et";
                default: return v.Secili(p) ? "seçili" : "—";
            }
        }

        void Satir(ListViewItem it)
        {
            var v = (Video)it.Tag;
            var d = new[] { Path.GetFileName(v.Dosya), v.TarihVar ? v.Zaman.ToString("dd.MM.yy HH:mm") : "—" }.Concat(Sutunlar.Select(p => DurumYazisi(v, p))).ToArray();
            while (it.SubItems.Count < d.Length) it.SubItems.Add("");
            for (int i = 0; i < d.Length; i++) if (it.SubItems[i].Text != d[i]) it.SubItems[i].Text = d[i];
            it.ToolTipText = v.Dosya;
        }

        static int siraSutunu = -1;   // 0: video adına, 1: tarihe göre; -1: eklenme sırası

        void ListeyiDoldur()
        {
            liste.Items.Clear();
            IEnumerable<Video> l = depo.Videolar.Where(x => x.Preset == depo.Ayar.Preset);
            if (siraSutunu == 0) l = l.OrderBy(x => Path.GetFileName(x.Dosya), new DogalSira());
            else if (siraSutunu == 1) l = l.OrderBy(x => x.TarihVar ? x.Zaman : DateTime.MaxValue).ThenBy(x => Path.GetFileName(x.Dosya), new DogalSira());
            foreach (var v in l) { var it = new ListViewItem { Tag = v }; Satir(it); liste.Items.Add(it); }
        }

        void Sirala(int sutun)
        {
            siraSutunu = sutun;
            var secili = Secililer();
            lock (depo.Kilit) ListeyiDoldur();
            foreach (ListViewItem it in liste.Items) if (secili.Contains((Video)it.Tag)) it.Selected = true;
            SeciliyiGoster();
        }

        void VideoEkle()
        {
            using (var d = new OpenFileDialog { Multiselect = true, Filter = "Video dosyaları|" + string.Join(";", Dosyalar.VideoUzantilari.Select(u => "*" + u)) + "|Tüm dosyalar|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK) Ekle(d.FileNames);
        }
        void KlasorEkle()
        {
            using (var d = new FolderBrowserDialog { Description = "Videoların olduğu klasörü seçin", ShowNewFolderButton = false })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try
                    {
                        var l = Directory.GetFiles(d.SelectedPath).Where(f => Dosyalar.VideoUzantilari.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, new DogalSira()).ToArray();
                        if (l.Length == 0) Uyar("Bu klasörde video dosyası yok.");
                        Ekle(l);
                    }
                    catch (Exception ex) { Uyar(ex.Message); }
        }

        void Ekle(string[] dosyalar)
        {
            int eklendi = 0; Video ilkEklenen = null; var atlanan = new List<string>();
            var onceki = new List<string>();
            Cursor = Cursors.WaitCursor;
            foreach (var f in dosyalar)
            {
                try
                {
                    var v = new Video { Dosya = f, Baslik = Path.GetFileNameWithoutExtension(f), Parmak = Depo.ParmakIzi(f), Preset = depo.Ayar.Preset };
                    lock (depo.Kilit)
                    {
                        // Aynı video başka sekmeye (başka Sayfaya) eklenebilir
                        if (depo.Videolar.Any(x => x.Parmak == v.Parmak && x.Preset == v.Preset)) { atlanan.Add(Path.GetFileName(f) + " (zaten listede)"); continue; }
                        depo.Videolar.Add(v);
                    }
                    if (Enumerable.Range(0, Video.Adet).Any(p => depo.Yuklenmis(v, p) != null)) onceki.Add(Path.GetFileName(f));
                    eklendi++;
                    if (ilkEklenen == null) ilkEklenen = v;
                }
                catch (Exception ex) { atlanan.Add(Path.GetFileName(f) + " (" + ex.Message + ")"); }
            }
            Cursor = Cursors.Default;
            depo.Kaydet(); ListeyiDoldur();
            if (ilkEklenen != null) liste.Items.Cast<ListViewItem>().First(i => i.Tag == ilkEklenen).Selected = true; else SeciliyiGoster();
            AltDurum(eklendi + " video eklendi.", Metin);
            var m = new List<string>();
            if (atlanan.Count > 0) m.Add("Eklenmeyenler:\n" + string.Join("\n", atlanan.Take(15)));
            if (onceki.Count > 0) m.Add("Daha önce yüklenmiş videolar (gönderirken yine sorulur):\n" + string.Join("\n", onceki.Take(15)));
            if (m.Count > 0) Uyar(string.Join("\n\n", m));
        }

        void Cikar()
        {
            var l = Secililer();
            if (l.Count == 0) return;
            if (l.Any(v => v.Isler.Any(s => s.Durum == Durum.Yukleniyor))) { Uyar("Yüklenmekte olan video listeden çıkarılamaz."); return; }
            if (!Sor(l.Count + " video listeden çıkarılsın mı?\n\nDosyalar silinmez. Platformlara yüklenmiş videolar da orada kalır.")) return;
            lock (depo.Kilit)
            {
                if (l.Any(v => v.Isler.Any(s => s.Durum == Durum.Yukleniyor))) return;
                foreach (var v in l) depo.Videolar.Remove(v);
            }
            depo.Kaydet(); ListeyiDoldur(); SeciliyiGoster();
        }

        // ---- Word / Excel ----
        void Aktar(bool excel)
        {
            var videolar = Secililer();
            if (videolar.Count < 2) videolar = liste.Items.Cast<ListViewItem>().Select(i => (Video)i.Tag).ToList();
            // Excel yalnız tarihi düzeltir: yüklenmiş ve "Kontrol et" videolar da alınır
            videolar = videolar.Where(v => excel ? !v.Isler.Any(s => s.Durum == Durum.Yukleniyor) : !v.Kilitli).ToList();
            if (videolar.Count == 0) { Uyar("Önce videoları ekleyin."); return; }
            using (var d = new OpenFileDialog { Filter = excel ? "Excel dosyası (*.xlsx)|*.xlsx" : "Word dosyası (*.docx)|*.docx" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string yontem;
                    List<Eslesme> l;
                    if (excel)
                    {
                        int sayfa = SayfaSor(Dosyalar.ExcelSayfalari(d.FileName));
                        if (sayfa < 0) return;
                        int ilk = SatirSec(Dosyalar.ExcelTarihSatirlari(d.FileName, sayfa));
                        if (ilk == -2) return;
                        int satir;
                        var secenekler = Dosyalar.ExcelSecenekleri(d.FileName, sayfa, ilk, out satir);
                        if (secenekler.Count == 0) { Uyar("Dosyada tarih bulunamadı."); return; }
                        var adaGore = Dosyalar.Excel(d.FileName, videolar, out yontem, sayfa, ilk);
                        int[] on;
                        if (yontem.Contains("video adlarına"))
                            on = videolar.Select(v => { var e = adaGore.FirstOrDefault(x => x.Video == v); return e == null ? -1 : secenekler.FindIndex(x => x.Etiket == e.Etiket && x.Tarih == e.Tarih && x.Saat == e.Saat); }).ToArray();
                        else
                            on = Dosyalar.NumarayaGore(videolar.Select(v => Path.GetFileNameWithoutExtension(v.Dosya)).ToList(), secenekler.Select(e => e.Etiket ?? "").ToList());
                        l = Eslestir(videolar, secenekler, on, "Excel satırı",
                            e => (e.Etiket == null ? "" : e.Etiket + "  ·  ") + (e.Tarih == null ? "" : e.Tarih.Value.ToString("dd.MM.yyyy")) + (e.Saat == null ? "" : " " + e.Saat.Value.ToString(@"hh\:mm")),
                            e => (e.Not == null ? "" : e.Not + "\r\n") + "Yayın: " + (e.Tarih == null ? "" : e.Tarih.Value.ToString("dd.MM.yyyy")) + (e.Saat == null ? "" : " " + e.Saat.Value.ToString(@"hh\:mm")));
                        if (l == null) return;
                        if (l.Count == 0) { AltDurum("Hiçbir videoya tarih seçilmedi.", Metin); return; }
                    }
                    else
                    {
                        l = Dosyalar.WordTablosu(d.FileName, videolar, out yontem);
                        var secenekler = l;
                        int[] ilk;
                        if (l.Count == 0)
                        {
                            secenekler = BaslikSec(Dosyalar.WordSatirlari(d.FileName), videolar);
                            if (secenekler == null) return;
                            ilk = Dosyalar.NumarayaGore(videolar.Select(v => Path.GetFileNameWithoutExtension(v.Dosya)).ToList(), secenekler.Select(e => e.Baslik ?? "").ToList());
                        }
                        else ilk = videolar.Select(v => secenekler.FindIndex(e => e.Video == v)).ToArray();
                        l = Eslestir(videolar, secenekler, ilk, "Word başlığı", e => e.Baslik ?? e.Aciklama ?? "?",
                            e => "Başlık: " + e.Baslik + "\r\n\r\n" + (e.Aciklama ?? "").Replace("\n", "\r\n"));
                        if (l == null) return;
                        if (l.Count == 0) { AltDurum("Hiçbir videoya başlık seçilmedi.", Metin); return; }
                    }
                    if (l.Count == 0) { Uyar("Dosyada bu videolar için bilgi bulunamadı."); return; }
                    lock (depo.Kilit) foreach (var e in l)
                    {
                        if (e.Video.Kilitli) e.Baslik = e.Aciklama = null;   // yüklenmiş videoda yalnız tarih
                        Uygula(e);
                    }
                    depo.Kaydet();
                    foreach (ListViewItem it in liste.Items) Satir(it);
                    SeciliyiGoster();
                    AltDurum(l.Count + " videoya bilgi aktarıldı.", Metin);
                }
                catch (Exception ex) { Uyar("Dosya okunamadı:\n" + ex.Message); }
            }
        }

        public static void Uygula(Eslesme e)
        {
            var v = e.Video;
            if (e.Baslik != null) v.Baslik = e.Baslik;
            if (e.Aciklama != null) v.Aciklama = e.Aciklama;
            if (e.Tarih != null) v.Zaman = e.Tarih.Value + (e.Saat ?? (v.TarihVar || v.Zaman.TimeOfDay != TimeSpan.Zero ? v.Zaman.TimeOfDay : TimeSpan.FromHours(12)));
            else if (e.Saat != null) v.Zaman = v.Zaman.Date + e.Saat.Value;
        }

        // Excel'de birden çok sayfa varsa hangisi (−1: vazgeçildi)
        int SayfaSor(List<string> adlar)
        {
            return adlar.Count < 2 ? 0 : SecimSor("Excel sayfası", "Hangi sayfadan alınsın?", adlar);
        }

        int SecimSor(string baslik, string soru, List<string> adlar)
        {
            int secim = -1;
            using (var f = new Form { Text = baslik, Font = Font, ClientSize = new Size(360, 60 + adlar.Count * 40), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, Icon = Icon })
            {
                Yazi(f, soru, 20, 16);
                for (int i = 0; i < adlar.Count; i++)
                {
                    int no = i;
                    var b = Dugme(adlar[i], 20, 46 + i * 40, 320, () => { secim = no; f.Close(); });
                    f.Controls.Add(b);
                }
                Tema.Uygula(f);
                f.ShowDialog(this);
            }
            return secim;
        }

        // Tarihlerin başlayacağı Excel satırı (−1: seçilecek satır yok, −2: vazgeçildi)
        int SatirSec(List<KeyValuePair<int, string>> satirlar)
        {
            if (satirlar.Count < 2) return -1;
            using (var f = new Form { Text = "Başlangıç satırını seçin", Font = Font, ClientSize = new Size(520, 560), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, Icon = Icon })
            {
                Yazi(f, "Listedeki ilk videonun satırına tıklayın; sonrakiler sırayla verilir.", 12, 10);
                var kutu = new ListBox { Location = new Point(12, 36), Size = new Size(496, 470), IntegralHeight = false, BackColor = Tema.Giris, ForeColor = Metin };
                foreach (var s in satirlar) kutu.Items.Add(s.Value);
                var devam = Dugme("Devam", 280, 518, 110, () => { });
                devam.DialogResult = DialogResult.OK; devam.Enabled = false;
                var vazgec = Dugme("Vazgeç", 398, 518, 110, () => { });
                vazgec.DialogResult = DialogResult.Cancel;
                kutu.SelectedIndexChanged += (o, e) => devam.Enabled = kutu.SelectedIndex >= 0;
                f.Controls.AddRange(new Control[] { kutu, devam, vazgec });
                f.CancelButton = vazgec;
                Tema.Uygula(f);
                return f.ShowDialog(this) == DialogResult.OK && kutu.SelectedIndex >= 0 ? satirlar[kutu.SelectedIndex].Key : -2;
            }
        }

        // Word satırları listelenir; ilk başlığa tıklanınca devamındakiler işaretlenir
        List<Eslesme> BaslikSec(List<WordSatiri> satirlar, List<Video> videolar)
        {
            using (var f = new Form { Text = "Başlıkları seçin", Font = Font, ClientSize = new Size(760, 560), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, Icon = Icon })
            {
                Yazi(f, "İLK başlık satırına tıklayın; devamındaki başlıklar kendiliğinden işaretlenir. Yanlış olanın işaretini kaldırın.", 12, 10);
                var kutu = new CheckedListBox { Location = new Point(12, 36), Size = new Size(736, 470), CheckOnClick = true, HorizontalScrollbar = true, IntegralHeight = false, BackColor = Tema.Giris, ForeColor = Metin };
                foreach (var s in satirlar) { var y = s.Yazi.Replace("\n", " "); kutu.Items.Add(y.Length > 130 ? y.Substring(0, 130) + "…" : y); }
                var sayac = Yazi(f, "", 12, 524);
                bool otomatik = false;
                Action say = () => sayac.Text = kutu.CheckedIndices.Count + " başlık seçildi · " + videolar.Count + " video";
                kutu.ItemCheck += (o, e) =>
                {
                    if (otomatik) return;
                    bool ilk = e.NewValue == CheckState.Checked && kutu.CheckedIndices.Count == 0;
                    int no = e.Index;
                    kutu.BeginInvoke((Action)(() =>
                    {
                        if (ilk) { otomatik = true; foreach (var i in Dosyalar.Basliklar(satirlar, no)) kutu.SetItemChecked(i, true); otomatik = false; }
                        say();
                    }));
                };
                say();
                var devam = Dugme("Devam", 520, 518, 110, () => { });
                devam.DialogResult = DialogResult.OK;
                var vazgec = Dugme("Vazgeç", 638, 518, 110, () => { });
                vazgec.DialogResult = DialogResult.Cancel;
                var temizle = Dugme("Temizle", 402, 518, 110, () => { otomatik = true; foreach (int i in kutu.CheckedIndices.Cast<int>().ToList()) kutu.SetItemChecked(i, false); otomatik = false; say(); });
                f.Controls.AddRange(new Control[] { kutu, temizle, devam, vazgec });
                f.CancelButton = vazgec;
                Tema.Uygula(f);
                if (f.ShowDialog(this) != DialogResult.OK) return null;
                var secili = kutu.CheckedIndices.Cast<int>().ToList();
                if (secili.Count == 0) { Uyar("Hiç başlık seçmediniz."); return null; }
                // Bütün seçilen başlıklar döner; hangi videoya gideceği tabloda belirlenir
                return Dosyalar.Bolumle(satirlar, secili, secili.Select(i => new Video()).ToList());
            }
        }

        // Word: video – başlık tablosu. "Aktar"a basılana kadar hiçbir şey yazılmaz
        List<Eslesme> Eslestir(List<Video> videolar, List<Eslesme> secenekler, int[] ilk, string sutunAdi, Func<Eslesme, string> yazi, Func<Eslesme, string> ayrinti)
        {
            using (var f = new Form { Text = "Aktarılacak bilgiler", Font = Font, ClientSize = new Size(900, 620), MinimumSize = new Size(700, 500), MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, Icon = Icon })
            {
                // Kutudaki yazılar birbirinden farklı olmalı; sırası = başlık sırası + 1
                var adlar = new List<string> { "(boş)" };
                foreach (var se in secenekler)
                {
                    var ad = yazi(se);
                    for (int n = 2; adlar.Contains(ad); n++) ad = yazi(se) + " (" + n + ")";
                    adlar.Add(ad);
                }

                var tablo = new DataGridView
                {
                    Location = new Point(12, 12), Size = new Size(876, 370), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                    AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false, MultiSelect = false,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, EditMode = DataGridViewEditMode.EditOnEnter,
                    BackgroundColor = Tema.Giris, GridColor = Tema.Kenar, EnableHeadersVisualStyles = false, BorderStyle = BorderStyle.FixedSingle
                };
                foreach (var st in new[] { tablo.DefaultCellStyle, tablo.ColumnHeadersDefaultCellStyle })
                { st.BackColor = st == tablo.DefaultCellStyle ? Tema.Giris : Tema.Dugme; st.ForeColor = Metin; }
                tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Video", ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable, FillWeight = 45 });
                var sutun = new DataGridViewComboBoxColumn { HeaderText = sutunAdi, FlatStyle = FlatStyle.Flat, FillWeight = 55 };
                sutun.Items.AddRange(adlar.ToArray());
                tablo.Columns.Add(sutun);
                for (int i = 0; i < videolar.Count; i++) tablo.Rows.Add(Path.GetFileName(videolar[i].Dosya), adlar[ilk[i] + 1]);

                Func<int, int> secim = i => adlar.IndexOf(tablo.Rows[i].Cells[1].Value as string ?? "(boş)") - 1;
                var aciklama = new TextBox { Location = new Point(12, 392), Size = new Size(876, 176), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, TabStop = false };
                Action goster = () =>
                {
                    var satir = tablo.CurrentRow;
                    int k = satir == null ? -1 : secim(satir.Index);
                    aciklama.Text = k < 0 ? "" : ayrinti(secenekler[k]);
                };
                tablo.CurrentCellDirtyStateChanged += (o, e) => { if (tablo.IsCurrentCellDirty) tablo.CommitEdit(DataGridViewDataErrorContexts.Commit); };
                tablo.CellValueChanged += (o, e) => goster();
                tablo.SelectionChanged += (o, e) => goster();

                var tamam = Dugme("Aktar", 660, 578, 110, () => { }); tamam.DialogResult = DialogResult.OK;
                var vazgec = Dugme("Vazgeç", 778, 578, 110, () => { }); vazgec.DialogResult = DialogResult.Cancel;
                tamam.Anchor = vazgec.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                f.Controls.AddRange(new Control[] { tablo, aciklama, tamam, vazgec });
                f.CancelButton = vazgec;
                Tema.Uygula(f);
                f.Shown += (o, e) => goster();
                if (f.ShowDialog(this) != DialogResult.OK) return null;
                tablo.EndEdit();

                var l = new List<Eslesme>();
                for (int i = 0; i < videolar.Count; i++)
                {
                    int k = secim(i);
                    var se = k < 0 ? null : secenekler[k];
                    if (se != null) l.Add(new Eslesme { Video = videolar[i], Baslik = se.Baslik, Aciklama = se.Aciklama, Tarih = se.Tarih, Saat = se.Saat });
                }
                return l;
            }
        }

        Form Pencere(string baslik, string metin)
        {
            var f = new Form { Text = baslik, Font = Font, ClientSize = new Size(632, 514), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, Icon = Icon };
            var t = new TextBox { Location = new Point(12, 12), Size = new Size(608, 452), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = metin, TabStop = false };
            f.Controls.Add(t);
            return f;
        }

        void Kilavuz()
        {
            string m = "Kılavuz bulunamadı.";
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("kilavuz-tr.md");
            if (s != null) using (var r = new StreamReader(s, Encoding.UTF8)) m = r.ReadToEnd().Replace("\r\n", "\n").Replace("\n", "\r\n").Replace("**", "").Replace("## ", "■ ").Replace("# ", "");
            var f = Pencere("Kılavuz", m);
            var k = Dugme("Kapat", 510, 474, 110, () => f.Close());
            f.Controls.Add(k); f.CancelButton = k;
            Tema.Uygula(f);
            f.Show(this);
        }

        // ---- Gönder ----
        public static List<string> Eksikler(Video v, Ayar a)
        {
            var e = new List<string>();
            var u = Path.GetExtension(v.Dosya).ToLowerInvariant();
            if (!File.Exists(v.Dosya)) e.Add("dosya bulunamadı");
            if (!v.Yt && !v.Fb && !v.Ig) e.Add("platform seçilmedi");
            if (!v.TarihVar) e.Add("yayın tarihi seçilmedi");
            if (v.Baslik.Trim() == "") e.Add("başlık boş");
            if (v.Yt)
            {
                if (a.YtYenileme == "") e.Add("YouTube bağlı değil");
                if (v.Baslik.Length > 100) e.Add("YouTube başlığı en fazla 100 harf olabilir");
                if (Encoding.UTF8.GetByteCount(v.Aciklama) > 5000) e.Add("YouTube açıklaması çok uzun (en fazla 5000)");
                if (v.Baslik.IndexOfAny(new[] { '<', '>' }) >= 0 || v.Aciklama.IndexOfAny(new[] { '<', '>' }) >= 0) e.Add("YouTube < ve > işaretlerini kabul etmiyor");
            }
            if (v.Fb && a.FbSayfaId == "") e.Add("Facebook bağlı değil");
            if (v.Ig)
            {
                if (a.IgId == "") e.Add("Instagram bağlı değil");
                if (Gonderici.InstagramYazisi(v).Length > 2200) e.Add("Instagram yazısı en fazla 2200 harf olabilir");
            }
            if ((v.Fb || v.Ig) && u != ".mp4" && u != ".mov") e.Add("Facebook ve Instagram için MP4 ya da MOV gerekir");
            return e;
        }

        void GonderTiklandi()
        {
            // Kutusu işaretli olup henüz gönderilmemiş bütün videolar
            var l = liste.Items.Cast<ListViewItem>().Select(i => (Video)i.Tag)
                .Where(v => Enumerable.Range(0, Video.Adet).Any(p => v.Secili(p) && v.Isler[p].Durum != Durum.Sirada && v.Isler[p].Durum != Durum.Yukleniyor && v.Isler[p].Durum != Durum.Tamam)).ToList();
            if (l.Count == 0) { Uyar("Gönderilecek video yok. Videoların platform kutularını işaretleyin."); return; }
            if (!Sor(l.Count + " video gönderilsin mi?")) return;
            var sorunlar = new List<string>();
            int siraya = 0;
            foreach (var v in l)
            {
                var e = Eksikler(v, depo.Ayar);
                if (e.Count > 0) { sorunlar.Add(Path.GetFileName(v.Dosya) + ": " + string.Join(", ", e)); continue; }
                for (int p = 0; p < Video.Adet; p++)
                {
                    var s = v.Isler[p];
                    if (!v.Secili(p) || s.Durum == Durum.Sirada || s.Durum == Durum.Yukleniyor || s.Durum == Durum.Tamam) continue;
                    string ad = "\"" + Path.GetFileName(v.Dosya) + "\" — " + depo.Ad(p);
                    var g = depo.Yuklenmis(v, p);
                    if (g != null && !Sor(ad + "\n\nBu video " + g.Tarih.ToString("dd.MM.yyyy HH:mm") + " tarihinde zaten yüklenmiş.\nYine de İKİNCİ KEZ yüklensin mi?")) continue;
                    var es = Sirada(v, p);
                    if (g == null && es != null && !Sor(ad + "\n\nBu video \"" + es.Preset + "\" sekmesinde zaten sırada.\nYine de İKİNCİ KEZ yüklensin mi?")) continue;
                    if (s.Durum == Durum.Belirsiz && !Sor(ad + "\n\n" + s.Not + "\n\nPlatformda kontrol ettiniz ve video orada yok mu? Tekrar yüklensin mi?")) continue;
                    bool hemen = false;
                    if (v.Zaman < DateTime.Now)
                    {
                        if (!Sor(ad + "\n\nSeçilen saat (" + v.Zaman.ToString("dd.MM.yyyy HH:mm") + ") geçmiş. Şimdi yayınlansın mı?")) continue;
                        hemen = true;
                    }
                    lock (depo.Kilit) v.Isler[p] = new Is { Durum = Durum.Sirada, HemenOk = hemen, Sayfa = SayfaKimligi(v, p) };
                    siraya++;
                }
            }
            depo.Kaydet();
            foreach (ListViewItem it in liste.Items) Satir(it);
            SeciliyiGoster();
            if (siraya > 0) AltDurum(siraya + " yükleme sıraya alındı. Instagram ve 6 aydan ileri Facebook videoları için program o saatte açık olmalı.", Metin);
            if (sorunlar.Count > 0) Uyar("Şunlar gönderilmedi:\n\n" + string.Join("\n", sorunlar.Take(15)));
        }

        // ---- Zamanlayıcı ----
        void Tik()
        {
            if (TekKopya.Cagrildi()) AnaGoster();
            lock (depo.Kilit) btnDurdur.Visible = depo.Videolar.Any(x => x.Isler.Any(k => k.Durum == Durum.Yukleniyor || k.Durum == Durum.Sirada));
            if (degisti)
            {
                degisti = false;
                foreach (ListViewItem it in liste.Items) Satir(it);
                var v = Secili;
                // Yazılan metin bölünmesin diye yalnız kilit durumu değişince yeniden doldurulur
                if (v != null && (v.Kilitli == txtBaslik.Enabled || v.Isler.Any(s => s.Durum == Durum.Tamam || s.Durum == Durum.Yukleniyor))) SeciliyiGoster(); else NotYaz(v);
                Video aktif = null; int ap = 0;
                lock (depo.Kilit) foreach (var x in depo.Videolar) for (int p = 0; p < Video.Adet; p++) if (x.Isler[p].Durum == Durum.Yukleniyor) { aktif = x; ap = p; }
                cubuk.Visible = aktif != null;
                if (aktif != null)
                {
                    cubuk.Value = Math.Max(0, Math.Min(100, aktif.Isler[ap].Yuzde));
                    AltDurum(depo.Ad(ap, aktif.Isler[ap].Sayfa) + " yükleniyor: " + Path.GetFileName(aktif.Dosya) + "  %" + aktif.Isler[ap].Yuzde, Metin);
                }
            }
            List<string> h;
            lock (haberler) { h = haberler.ToList(); haberler.Clear(); }
            foreach (var s in h) Haber(s);
            if (!soruyor) KacanlariSor();
        }

        void Haber(string s)
        {
            AltDurum(s, s.Contains("hata:") ? Tema.Kirmizi : s.Contains("— Sırada:") ? Tema.Turuncu : Tema.Yesil);
            var n = tepsi;
            if (n == null)
            {
                if (haber == null) haber = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = Baslik };
                haber.Visible = true; n = haber;
            }
            n.ShowBalloonTip(8000, Baslik, s.Length > 250 ? s.Substring(0, 250) : s, ToolTipIcon.Info);
        }

        // Program kapalıyken saati geçen videolar gönderilmeden önce sorulur
        void KacanlariSor()
        {
            Video v = null; int p = 0;
            lock (depo.Kilit) foreach (var x in depo.Videolar) for (int i = 0; i < Video.Adet && v == null; i++) if (x.Isler[i].Durum == Durum.Kacti) { v = x; p = i; }
            if (v == null) return;
            soruyor = true;
            AnaGoster();
            bool evet = Sor("\"" + Path.GetFileName(v.Dosya) + "\" — " + depo.Ad(p) + "\n\nPlanlanan saat (" + v.Zaman.ToString("dd.MM.yyyy HH:mm") + ") geçti. Şimdi gönderilsin mi?");
            lock (depo.Kilit) if (v.Isler[p].Durum == Durum.Kacti) v.Isler[p] = evet ? new Is { Durum = Durum.Sirada, HemenOk = true, Sayfa = v.Isler[p].Sayfa != "" ? v.Isler[p].Sayfa : SayfaKimligi(v, p) } : new Is { Not = "Saati geçti, gönderilmedi." };
            depo.Kaydet();
            degisti = true;
            soruyor = false;
        }

        // Listedeki sütun sırası
        static readonly int[] Sutunlar = { 0, 1, 2 };

        string SayfaKimligi(Video v, int p)
        {
            if (p == 0) return "";
            var s = depo.SekmeSayfasi(v.Preset);
            return s != "" ? s : depo.Ayar.FbSayfaId;
        }

        // Aynı dosya başka bir sekmede aynı yere sırada mı?
        Video Sirada(Video v, int p)
        {
            var sayfa = SayfaKimligi(v, p);
            lock (depo.Kilit)
                return depo.Videolar.FirstOrDefault(x => x != v && x.Parmak == v.Parmak && (x.Isler[p].Durum == Durum.Sirada || x.Isler[p].Durum == Durum.Yukleniyor) && (p == 0 || x.Isler[p].Sayfa == sayfa));
        }


        // ================= YouTube =================
        void YouTubeSekmesi(Panel p)
        {
            Yazi(p, "1. Google'dan aldığınız client_secret JSON dosyasını seçin.\n2. \"YouTube'a Bağlan\"a basın, açılan tarayıcıda hesabınıza izin verin.\nAdım adım anlatım sağ üstteki ? (Kılavuz) düğmesinde.", 12, 14, 900, 60);
            p.Controls.Add(Dugme("JSON Dosyasını Seç", 12, 86, 180, () =>
            {
                using (var d = new OpenFileDialog { Filter = "Google JSON (*.json)|*.json" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        string k, g; YouTube.DosyaOku(File.ReadAllText(d.FileName), out k, out g);
                        var a = depo.Ayar; a.YtKimlik = k; a.YtGizli = Gizle.Sakla(g); a.YtYenileme = ""; a.YtKanal = ""; YouTube.Unut();
                        depo.Kaydet(); Durumlar();
                    }
                    catch (Exception ex) { Uyar(ex.Message); }
                }
            }));
            p.Controls.Add(Dugme("YouTube'a Bağlan", 200, 86, 180, () =>
            {
                var a = depo.Ayar;
                if (a.YtKimlik == "") { Uyar("Önce JSON dosyasını seçin."); return; }
                ArkaPlan("Tarayıcıda Google onayı bekleniyor…", () =>
                {
                    var t = YouTube.Baglan(a.YtKimlik, Gizle.Ac(a.YtGizli), () => iptal);
                    a.YtYenileme = Gizle.Sakla(t);
                    a.YtKanal = YouTube.KanalAdi(a);
                    listeler = YouTube.Listeler(a);
                }, () => { depo.Kaydet(); Durumlar(); SeciliyiGoster(); });
            }));
            p.Controls.Add(Dugme("Bağlantıyı Kaldır", 388, 86, 150, () =>
            {
                if (!Sor("YouTube bağlantısı bu bilgisayardan silinsin mi?")) return;
                var a = depo.Ayar; a.YtYenileme = ""; a.YtKanal = ""; YouTube.Unut(); listeler.Clear();
                depo.Kaydet(); Durumlar(); SeciliyiGoster();
            }));
            lblYt = Yazi(p, "", 12, 130, 900, 24);
            chkCocuk = new CheckBox { Text = "Videolarım çocuklara özel içerik (YouTube bunu soruyor; çoğu kanal için işaretsiz kalır)", Location = new Point(12, 164), AutoSize = true, Checked = depo.Ayar.YtCocuk };
            chkCocuk.CheckedChanged += (o, e) => { depo.Ayar.YtCocuk = chkCocuk.Checked; depo.Kaydet(); };
            p.Controls.Add(chkCocuk);
        }

        void ListeleriAl()
        {
            var l = new List<string[]>();
            ArkaPlan("Oynatma listeleri alınıyor…", () => l = YouTube.Listeler(depo.Ayar), () => { listeler = l; SeciliyiGoster(); AltDurum(l.Count + " oynatma listesi alındı.", Metin); });
        }

        // ================= Facebook / Instagram =================
        void FacebookSekmesi(Panel p)
        {
            var a = depo.Ayar;
            Yazi(p, "Yalnız Facebook SAYFASINA yüklenir. Üç bilgiyi nereden alacağınız ? (Kılavuz) düğmesinde adım adım yazıyor.", 12, 14, 900, 24);
            Yazi(p, "Uygulama Kimliği (App ID)", 12, 50);
            txtApp = new TextBox { Location = new Point(230, 47), Size = new Size(420, 26), Text = a.FbAppId };
            Yazi(p, "Uygulama Gizli Anahtarı", 12, 84);
            txtGizli = new TextBox { Location = new Point(230, 81), Size = new Size(420, 26), UseSystemPasswordChar = true, Text = Gizle.Ac(a.FbGizli) };
            Yazi(p, "Erişim Jetonu (Access Token)", 12, 118);
            txtJeton = new TextBox { Location = new Point(230, 115), Size = new Size(420, 26), UseSystemPasswordChar = true };
            p.Controls.AddRange(new Control[] { txtApp, txtGizli, txtJeton });
            p.Controls.Add(Dugme("Facebook'a Bağlan", 230, 152, 180, () =>
            {
                string id = txtApp.Text.Trim(), g = txtGizli.Text.Trim(), j = txtJeton.Text.Trim();
                if (id == "" || g == "" || j == "" || !id.All(char.IsDigit)) { Uyar("Üç kutuyu da doldurun. Uygulama Kimliği yalnız rakamdır."); return; }
                string uzun = null; List<MetaSayfa> l = null;
                ArkaPlan("Facebook'a bağlanılıyor…", () => l = Meta.Baglan(id, g, j, out uzun), () =>
                {
                    a.FbAppId = id; a.FbGizli = Gizle.Sakla(g); a.FbJeton = Gizle.Sakla(uzun); a.FbTarih = DateTime.Now;
                    txtJeton.Text = "";
                    lock (depo.Kilit) foreach (var s in l) a.Sayfalar[s.Id] = new SayfaBilgi { Ad = s.Ad, Jeton = Gizle.Sakla(s.Jeton), IgId = s.IgId ?? "", IgAd = s.IgAd ?? "" };
                    a.FbUzunOlmaz = false;
                    depo.SayfaSekmeleriniKur(l.Select(s => s.Id).ToList());
                    depo.Kaydet();
                    lock (depo.Kilit) ListeyiDoldur();
                    SekmeleriCiz(); Durumlar(); SeciliyiGoster();
                });
            }));
            lblFb = Yazi(p, "", 12, 196, 900, 48);
        }

        void InstagramSekmesi(Panel p)
        {
            Yazi(p, "Instagram, Facebook bağlantısı üzerinden çalışır: önce Facebook bölümünden bağlanın.\n\n" +
                    "• Instagram hesabınız \"İşletme\" ya da \"İçerik üretici\" hesabı olmalı ve Facebook Sayfanıza bağlı olmalı.\n" +
                    "• Videolar Reels olarak yayınlanır. Instagram yazısı = başlık + açıklama.\n" +
                    "• Instagram ileri tarihe planlamaya izin vermiyor: program o saatte açık olmalı, videoyu kendisi gönderir.", 12, 14, 900, 110);
            lblIg = Yazi(p, "", 12, 136, 900, 24);
        }

        void Durumlar()
        {
            var a = depo.Ayar;
            if (lblYt != null) lblYt.Text = a.YtYenileme != "" ? "✓ Bağlı: " + a.YtKanal : a.YtKimlik != "" ? "JSON dosyası alındı. Şimdi \"YouTube'a Bağlan\"a basın." : "Bağlı değil.";
            if (lblFb != null)
            {
                var adlar = a.Sekmeler.Select(x => depo.Sayfa(depo.SekmeSayfasi(x))).Where(x => x != null).Select(x => x.Ad).Distinct().ToList();
                lblFb.Text = adlar.Count == 0 ? "Bağlı değil." : "✓ Bağlı Sayfalar: " + string.Join(", ", adlar);
            }
            if (chkFb != null) chkFb.Text = a.Sayfalar.Count > 1 && a.FbSayfaId != "" ? "Facebook: " + a.FbSayfaAd : "Facebook";
            if (liste != null)
            {
                for (int i = 0; i < liste.Columns.Count; i++)
                {
                    if (i >= 2) { int p = Sutunlar[i - 2]; liste.Columns[i].Text = depo.Ad(p) + " Tarihi"; }
                }
                SutunlariAyarla();
                foreach (ListViewItem it in liste.Items) Satir(it);
            }
            if (lblIg != null) lblIg.Text = a.IgId != "" ? "✓ Bağlı: @" + a.IgAd : a.FbSayfaId != "" ? "Seçili Sayfaya bağlı bir Instagram işletme hesabı bulunamadı." : "Bağlı değil.";
        }

        // ================= Sekmeler =================

        // Pencere yeni bilgilerle yeniden kurulur; boyutu korunur
        void YenidenAc()
        {
            Program.Buyuk = WindowState == FormWindowState.Maximized;
            Program.Yer = Program.Buyuk ? RestoreBounds : Bounds;
            Program.Yeniden = true; cikiliyor = true; Close();
        }

        Form KucukPencere(string baslik, int en, int boy)
        {
            return new Form { Text = baslik, Font = Font, ClientSize = new Size(en, boy), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, Icon = Icon };
        }

        // Sekme düğmeleri satırın genişliğini paylaşır; sonda "+"
        void SekmeleriCiz()
        {
            var eski = sekmeSatiri.Controls.Cast<Control>().ToList();
            sekmeSatiri.Controls.Clear();
            foreach (var c in eski) c.Dispose();
            var adlar = depo.Ayar.Sekmeler;
            float olcek = Math.Max(1f, CurrentAutoScaleDimensions.Width / 96f);
            int boy = sekmeSatiri.Height, ara = (int)(4 * olcek), arti = boy + ara;
            int en = Math.Max(1, Math.Min((int)(170 * olcek), (sekmeSatiri.Width - arti) / adlar.Count - ara));
            for (int i = 0; i <= adlar.Count; i++)
            {
                string ad = i < adlar.Count ? adlar[i] : null;
                var b = new Button { Text = ad ?? "+", Tag = "sabit", FlatStyle = FlatStyle.Flat, UseMnemonic = false, AutoEllipsis = true, Cursor = Cursors.Hand };
                b.SetBounds(i * (en + ara), 0, ad == null ? boy : en, boy);
                // Tıklanan düğme yeniden çizilebilsin diye iş tıklama bittikten sonra yapılır
                b.Click += (o, e) => BeginInvoke((Action)(() => SekmeTiklandi(ad)));
                sekmeSatiri.Controls.Add(b);
            }
            SekmeleriBoya();
        }

        void SekmeleriBoya()
        {
            for (int i = 0; i < sekmeSatiri.Controls.Count; i++)
            {
                var b = (Button)sekmeSatiri.Controls[i];
                bool acik = i < depo.Ayar.Sekmeler.Count && depo.Ayar.Sekmeler[i] == depo.Ayar.Preset;
                b.BackColor = acik ? Tema.Mavi : Tema.Dugme;
                b.ForeColor = acik ? Color.White : Metin;
                b.FlatAppearance.BorderColor = acik ? Tema.Mavi : Tema.Kenar;
            }
        }

        // ad == null: "+". Aynı sekmeye çift tıklanınca adı sorulur
        void SekmeTiklandi(string ad)
        {
            if (ad == null)
            {
                // Birden çok Sayfa varsa yeni sekmenin hangisine göndereceği sorulur
                var idler = depo.Ayar.Sayfalar.Keys.ToList();
                string sayfa = idler.Count == 1 ? idler[0] : "";
                if (depo.Ayar.SayfaSekmeli && idler.Count > 1)
                {
                    int i = SecimSor("Yeni sekme", "Bu sekme hangi Sayfaya göndersin?", idler.Select(x => depo.Ayar.Sayfalar[x].Ad).ToList());
                    if (i < 0) return;
                    sayfa = idler[i];
                }
                var yeni = depo.SekmeEkle(depo.Ayar.SayfaSekmeli ? sayfa : ""); SekmeAc(yeni); SekmeleriCiz(); return;
            }
            bool cift = ad == sonSekme && Environment.TickCount - sonTik <= SystemInformation.DoubleClickTime;
            sonSekme = cift ? null : ad; sonTik = Environment.TickCount;
            if (cift) SekmeAdiSor(ad); else SekmeAc(ad);
        }

        void SekmeAc(string ad)
        {
            if (ad == depo.Ayar.Preset) return;
            depo.PresetAc(ad);
            depo.Kaydet();
            lock (depo.Kilit) ListeyiDoldur();
            Durumlar();
            SeciliyiGoster();
            SekmeleriBoya();
        }

        void SekmeAdiSor(string eski)
        {
            using (var f = KucukPencere("Sekme adı", 360, 110))
            {
                Yazi(f, "Sekmenin yeni adı", 16, 12);
                var t = new TextBox { Location = new Point(16, 36), Size = new Size(328, 26), Text = eski, MaxLength = 40 };
                var tamam = Dugme("Kaydet", 120, 70, 110, () => { }); tamam.DialogResult = DialogResult.OK;
                var vazgec = Dugme("Vazgeç", 234, 70, 110, () => { }); vazgec.DialogResult = DialogResult.Cancel;
                f.Controls.AddRange(new Control[] { t, tamam, vazgec });
                f.AcceptButton = tamam; f.CancelButton = vazgec;
                Tema.Uygula(f);
                if (f.ShowDialog(this) != DialogResult.OK) return;
                var ad = t.Text.Trim();
                if (ad == "") return;
                if (!depo.SekmeAdi(eski, ad)) { Uyar("\"" + ad + "\" adında bir sekme zaten var. Başka bir ad yazın."); return; }
                depo.Kaydet();
                SekmeleriCiz();
            }
        }

        // ================= Platformda zaten olanlar =================
        void YukluleriKontrolEt()
        {
            var videolar = Secililer();
            if (videolar.Count < 2) videolar = liste.Items.Cast<ListViewItem>().Select(i => (Video)i.Tag).ToList();
            if (videolar.Count == 0) { Uyar("Önce videoları ekleyin."); return; }
            var a = depo.Ayar;
            // Kontrol sürerken sekme değişse de başladığı Sayfalar kullanılır
            string s1 = a.FbSayfaId, j1 = a.FbSayfaJeton, ig = a.IgId;
            var sayfaKimlik = new[] { "", s1, s1 };
            var bulunan = new List<Tuple<Video, int, PlatformVideo>>();
            var hatalar = new List<string>();
            var ytTarih = new Dictionary<Video, DateTime>(); var fbTarih = new Dictionary<Video, DateTime>(); var igTarih = new Dictionary<Video, DateTime>();
            var fbYeni = new Dictionary<Video, string>(); // Facebook'ta yeni numarayla bulunanlar
            ArkaPlan("Platformlardaki videolar alınıyor…", () =>
            {
                var kaynaklar = new List<KeyValuePair<int, Func<List<PlatformVideo>>>>();
                if (a.YtYenileme != "") kaynaklar.Add(new KeyValuePair<int, Func<List<PlatformVideo>>>(0, () => YouTube.Videolarim(a)));
                if (s1 != "") kaynaklar.Add(new KeyValuePair<int, Func<List<PlatformVideo>>>(1, () => Meta.FacebookVideolari(s1, j1)));
                if (ig != "") kaynaklar.Add(new KeyValuePair<int, Func<List<PlatformVideo>>>(2, () => Meta.InstagramVideolari(ig, j1)));
                if (kaynaklar.Count == 0) throw new Exception("Önce YouTube ya da Facebook'a bağlanın.");
                foreach (var k in kaynaklar)
                    try
                    {
                        var l = k.Value();
                        foreach (var v in videolar)
                        {
                            var d = v.Isler[k.Key].Durum;
                            if (d == Durum.Tamam || d == Durum.Yukleniyor) continue;
                            var x = Yuklu.Bul(v, k.Key, l);
                            if (x != null) bulunan.Add(Tuple.Create(v, k.Key, x));
                        }
                    }
                    catch (Exception ex) { hatalar.Add(depo.Ad(k.Key) + ": " + ex.Message); }

                // Platformdaki yayın tarihleri: yüklü olanların ve şimdi bulunanların
                Func<Video, int, string> kimlik = (v, p) =>
                {
                    var s = v.Isler[p];
                    if (s.Durum == Durum.Tamam) return s.VideoId;
                    var b = bulunan.FirstOrDefault(x => x.Item1 == v && x.Item2 == p);
                    return b == null ? "" : b.Item3.Id;
                };
                if (a.YtYenileme != "")
                    try
                    {
                        var idler = videolar.Select(v => kimlik(v, 0)).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
                        var t = YouTube.Tarihler(a, idler);
                        foreach (var v in videolar) { DateTime z; var id = kimlik(v, 0); if (!string.IsNullOrEmpty(id) && t.TryGetValue(id, out z)) ytTarih[v] = z; }
                    }
                    catch (Exception ex) { hatalar.Add("YouTube tarihleri: " + ex.Message); }
                foreach (var v in videolar)
                {
                    var id = kimlik(v, 1);
                    if (string.IsNullOrEmpty(id)) continue;
                    var sayfa = v.Isler[1].Durum == Durum.Tamam && v.Isler[1].Sayfa != "" ? depo.Sayfa(v.Isler[1].Sayfa) : null;
                    var jeton = sayfa != null ? sayfa.Jeton : j1;
                    if (jeton == "") continue;
                    try { var t = Meta.Tarih(id, jeton); if (t != null) fbTarih[v] = t.Value; }
                    // Bir videoda hata olsa da kalanlar kontrol edilir
                    catch (Exception ex)
                    {
                        var yeni = Meta.Bulunamadi(ex.Message) ? Meta.YeniKayit(v, sayfa != null ? v.Isler[1].Sayfa : s1, jeton, id) : null;
                        if (yeni != null)
                        {
                            fbYeni[v] = yeni.Id;
                            if (yeni.Tarih != null) fbTarih[v] = yeni.Tarih.Value;
                            continue;
                        }
                        var h = Meta.Bulunamadi(ex.Message) ? "Facebook'ta bulunamadı: " + Path.GetFileName(v.Dosya) : "Facebook tarihleri: " + ex.Message;
                        if (!hatalar.Contains(h)) hatalar.Add(h);
                    }
                }
                foreach (var v in videolar)
                {
                    var id = kimlik(v, 2);
                    if (string.IsNullOrEmpty(id) || j1 == "") continue;
                    try { var t = Meta.InstagramTarih(id, j1); if (t != null) igTarih[v] = t.Value; }
                    catch (Exception ex) { hatalar.Add("Instagram tarihleri: " + ex.Message); break; }
                }
            }, () =>
            {
                if (hatalar.Count > 0) Uyar("Kontrol edilemeyenler:\n" + string.Join("\n", hatalar));
                // Platformdaki tarihler listeye yazılır; programdaki yayın tarihi değişmez
                Func<int> tarihleriYaz = () =>
                {
                    var alinan = new[] { ytTarih, fbTarih, igTarih };
                    var yazilan = new HashSet<Video>();
                    lock (depo.Kilit)
                        foreach (var v in videolar)
                            for (int p = 0; p < Video.Adet; p++)
                            {
                                DateTime t;
                                if (v.Isler[p].Durum != Durum.Tamam || !alinan[p].TryGetValue(v, out t)) continue;
                                v.Isler[p].Yayin = t; yazilan.Add(v);
                            }
                    lock (depo.Kilit)
                        foreach (var x in fbYeni)
                            if (x.Key.Isler[1].Durum == Durum.Tamam) x.Key.Isler[1].VideoId = x.Value;
                    // YouTube ve Facebook aynı tarihteyse yayın tarihi o olur
                    lock (depo.Kilit)
                        foreach (var v in yazilan)
                        {
                            var y = v.Isler[0]; var f_ = v.Isler[1];
                            if (y.Durum == Durum.Tamam && f_.Durum == Durum.Tamam && y.Yayin != null && f_.Yayin != null && Math.Abs((y.Yayin.Value - f_.Yayin.Value).TotalMinutes) < 1)
                                v.Zaman = y.Yayin.Value;
                        }
                    depo.Kaydet();
                    foreach (ListViewItem it in liste.Items) Satir(it);
                    return yazilan.Count;
                };
                if (bulunan.Count == 0)
                {
                    int n = tarihleriYaz();
                    SeciliyiGoster();
                    AltDurum(n > 0 ? n + " videonun platform tarihi listeye yazıldı." : "Platformlarda bu videolardan bulunamadı.", Metin);
                    return;
                }
                var sb = new StringBuilder("Bunlar zaten yüklü görünüyor. İşaretlenirse bir daha gönderilmez.\r\n\r\n");
                foreach (var g in bulunan.GroupBy(b => b.Item1))
                    sb.AppendLine("● " + Path.GetFileName(g.Key.Dosya) + " — " + string.Join(", ", g.Select(b => depo.Ad(b.Item2))));
                using (var f = Pencere("Yüklü olanlar", sb.ToString()))
                {
                    var tamam = Dugme("İşaretle", 392, 474, 110, () => { }); tamam.DialogResult = DialogResult.OK;
                    var vazgec = Dugme("Vazgeç", 510, 474, 110, () => { }); vazgec.DialogResult = DialogResult.Cancel;
                    f.Controls.Add(tamam); f.Controls.Add(vazgec); f.CancelButton = vazgec;
                    Tema.Uygula(f);
                    if (f.ShowDialog(this) != DialogResult.OK) { tarihleriYaz(); return; }
                }
                lock (depo.Kilit)
                    foreach (var b in bulunan)
                    {
                        var v = b.Item1; int p = b.Item2;
                        if (v.Isler[p].Durum == Durum.Yukleniyor) continue;
                        v.Isler[p] = new Is { Durum = Durum.Tamam, Yuzde = 100, VideoId = b.Item3.Id, Sayfa = sayfaKimlik[p], Not = "Platformda zaten var" };
                        depo.Gecmis.Add(new Gecmis { Parmak = v.Parmak, Platform = Depo.Anahtar(p, sayfaKimlik[p]), VideoId = b.Item3.Id, Tarih = DateTime.Now });
                    }
                tarihleriYaz();
                SeciliyiGoster();
                AltDurum(bulunan.Count + " kayıt yüklü olarak işaretlendi.", Tema.Yesil);
            });
        }

        // ================= Pencere boyutu =================
        // Büyütünce liste ve açıklama kutusu büyür; sağdaki alanlar sağda, alttakiler altta kalır
        void Buyutulebilir(Panel header)
        {
            var sagUst = AnchorStyles.Top | AnchorStyles.Right;
            var tum = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            int orta = liste.Right;
            foreach (Control c in header.Controls) if (c.Left > header.Width * 2 / 3) c.Anchor = sagUst;
            header.Anchor = sagUst | AnchorStyles.Left;
            foreach (Control c in sekme[0].Controls)
            {
                if (c == liste) c.Anchor = tum;
                else if (c == sekmeSatiri) c.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                else if (c.Left < orta) { if (c.Top > liste.Top) c.Anchor = AnchorStyles.Bottom | AnchorStyles.Left; }
                else if (c == txtAciklama) c.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
                else c.Anchor = c.Top > txtAciklama.Bottom ? AnchorStyles.Bottom | AnchorStyles.Right : sagUst;
            }
            foreach (var p in sekme) p.Anchor = tum;
            foreach (Control c in Controls)
                if (c != header && !(c is Panel) && c.Top > sekme[0].Top)
                    c.Anchor = c == lblAltDurum ? AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
                        : AnchorStyles.Bottom | (c.Left > ClientSize.Width / 2 ? AnchorStyles.Right : AnchorStyles.Left);
            // Dört sekme düğmesi genişliği paylaşır
            int kenar = sekmeDugme[0].Left, ara = sekmeDugme[1].Left - sekmeDugme[0].Right;
            Resize += (o, e) =>
            {
                int en = (ClientSize.Width - 2 * kenar - 3 * ara) / 4;
                for (int i = 0; i < 4; i++) sekmeDugme[i].SetBounds(kenar + i * (en + ara), sekmeDugme[i].Top, en, sekmeDugme[i].Height);
            };
            liste.SizeChanged += (o, e) => SutunlariAyarla();
            sekmeSatiri.SizeChanged += (o, e) => SekmeleriCiz();
            // Ekran küçükse (yüksek ölçek) pencere ekrana sığacak kadar kısalır
            var alan = Screen.PrimaryScreen.WorkingArea;
            MinimumSize = new Size(Math.Min(Width, alan.Width), Math.Min(Height, alan.Height));
            Size = MinimumSize;
            // Yeniden kurulunca eski boyut korunur
            if (!Program.Yer.IsEmpty) { StartPosition = FormStartPosition.Manual; Bounds = Program.Yer; if (Program.Buyuk) WindowState = FormWindowState.Maximized; }
        }

        // Fazla genişlik video adı sütununa verilir
        void SutunlariAyarla()
        {
            float olcek = Math.Max(1f, CurrentAutoScaleDimensions.Width / 96f);
            var en = new[] { 190, 96, 106, 106, 106 };
            int toplam = 0;
            for (int i = 1; i < en.Length; i++) { liste.Columns[i].Width = (int)(en[i] * olcek); toplam += liste.Columns[i].Width; }
            liste.Columns[0].Width = Math.Max((int)(en[0] * olcek), liste.ClientSize.Width - toplam - 4);
        }

        // ================= Pencere, saat yanı =================
        void Kapaniyor(object o, FormClosingEventArgs e)
        {
            depo.Kaydet();
            if (Demo || Program.Yeniden)
            {
                if (Program.Yeniden && soruyor) { e.Cancel = true; Program.Yeniden = false; }
                return;
            }
            if (chkTepsi.Checked && e.CloseReason == CloseReason.UserClosing && !cikiliyor) { e.Cancel = true; TepsiyeKucult(); return; }
            if (e.CloseReason != CloseReason.UserClosing && !cikiliyor) return;
            string m = null;
            lock (depo.Kilit)
            {
                if (gonderici.Calisiyor) m = "Yükleme sürüyor; program kapanırsa yarıda kalır.";
                else if (depo.Videolar.Any(v => v.Isler.Any(s => s.Durum == Durum.Sirada))) m = "Sırada bekleyen videolar var; program kapalıyken gönderilmez.";
            }
            if (m != null && !Sor(m + "\n\nYine de kapatılsın mı?")) { e.Cancel = true; cikiliyor = false; }
        }

        void TepsiyeKucult()
        {
            Hide();
            if (tepsi != null) return;
            var menu = new ContextMenuStrip();
            menu.Items.Add("Programı Aç", null, (o, e) => AnaGoster());
            menu.Items.Add("Çıkış", null, (o, e) => { AnaGoster(); cikiliyor = true; Close(); });
            tepsi = new NotifyIcon { Icon = Icon ?? SystemIcons.Application, Text = Baslik, ContextMenuStrip = menu, Visible = true };
            tepsi.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) AnaGoster(); };
            if (haber != null) haber.Visible = false;
        }
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        void AnaGoster()
        {
            Show(); if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate(); TepsiKaldir();
            try { SetForegroundWindow(Handle); } catch { }
        }
        void TepsiKaldir()
        {
            if (tepsi == null) return;
            var menu = tepsi.ContextMenuStrip;
            tepsi.Visible = false; tepsi.Dispose(); tepsi = null;
            if (menu != null && IsHandleCreated && !IsDisposed) BeginInvoke((Action)menu.Dispose);
        }
    }

    // "Video 2", "Video 10"dan önce gelsin
    class DogalSira : IComparer<string>
    {
        static string Anahtar(string s) { return System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant(), @"\d+", m => m.Value.PadLeft(12, '0')); }
        public int Compare(string a, string b) { return string.CompareOrdinal(Anahtar(a), Anahtar(b)); }
    }
}
