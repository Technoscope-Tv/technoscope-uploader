// Technoscope Uploader — liste, ayarlar, geçmiş, sıra ve Word / Excel okuma
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace Technoscope
{
    public enum Durum { Yok, Sirada, Yukleniyor, Tamam, Hata, Kacti, Belirsiz }

    public class Is
    {
        public Durum Durum; public int Yuzde; public string Not = "", VideoId = ""; public bool HemenOk; public DateTime? Yayin;   // platformdaki yayın tarihi
        public string Sayfa = "";   // sıraya alınırken seçili Facebook Sayfası
    }

    public class Video
    {
        public string Dosya = "", Baslik = "", Aciklama = "", ListeId = "", Parmak = "";
        public string Preset = "";   // hangi sekmede
        public DateTime Zaman = TarihYok;
        public bool Yt, Fb, Ig;
        public bool Fb2;   // yalnız eski listeleri okumak için
        // 0 YouTube, 1 Facebook (sekmenin Sayfası), 2 Instagram
        public const int Adet = 3;
        public Is[] Isler = { new Is(), new Is(), new Is() };
        public bool Secili(int p) { return p == 0 ? Yt : p == 1 ? Fb : Ig; }
        public static readonly DateTime TarihYok = new DateTime(2000, 1, 1);
        public bool TarihVar { get { return Zaman.Year > 2000; } }
        public bool Kilitli { get { return Isler.Any(i => i.Durum == Durum.Yukleniyor || i.Durum == Durum.Tamam || i.Durum == Durum.Belirsiz); } }
    }

    public class Gecmis { public string Parmak = "", Platform = "", VideoId = ""; public DateTime Tarih; }

    public class Ayar
    {
        public string YtKimlik = "", YtGizli = "", YtYenileme = "", YtKanal = "";
        public bool YtCocuk;
        public string FbAppId = "", FbGizli = "", FbJeton = "", FbSayfaId = "", FbSayfaAd = "", FbSayfaJeton = "", IgId = "", IgAd = "";
        public DateTime FbTarih;
        public bool FbUzunOlmaz;   // Facebook 29 günden ileriye planlamayı reddettiyse
        public Dictionary<string, SayfaBilgi> Sayfalar = new Dictionary<string, SayfaBilgi>();   // sıradaki videolar kendi Sayfasına gider
        public string Preset = "";
        public Dictionary<string, PresetBilgi> Presetler = new Dictionary<string, PresetBilgi>();
        public List<string> Sekmeler = new List<string>();
        public bool SayfaSekmeli;   // her sekmenin bir Facebook Sayfası var
        public string FbSayfa2Id = "", FbSayfa2Ad = "", FbSayfa2Jeton = "";
        public string Tema = "";
        public bool Tepsi, SaatYaninda;
    }

    public class SayfaBilgi { public string Ad = "", Jeton = "", IgId = "", IgAd = ""; }
    public class PresetBilgi { public string Sayfa1 = "", Sayfa2 = ""; }

    // Gizli anahtarlar dosyada Windows kullanıcısına şifreli durur
    public static class Gizle
    {
        public static string Sakla(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
        }
        public static string Ac(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }
    }

    public class Depo
    {
        public readonly object Kilit = new object();
        public readonly string Klasor;
        public Ayar Ayar = new Ayar();
        public List<Video> Videolar = new List<Video>();
        public List<Gecmis> Gecmis = new List<Gecmis>();

        public Depo(string klasor)
        {
            Klasor = klasor;
            try { Directory.CreateDirectory(klasor); } catch { }
            Ayar = Oku<Ayar>("ayar.json") ?? new Ayar();
            Videolar = Oku<List<Video>>("liste.json") ?? new List<Video>();
            Gecmis = Oku<List<Gecmis>>("gecmis.json") ?? new List<Gecmis>();
            foreach (var v in Videolar)
            {
                v.Zaman = Yerel(v.Zaman);
                if (v.Isler.Length < Video.Adet) v.Isler = v.Isler.Concat(Enumerable.Range(v.Isler.Length, Video.Adet - v.Isler.Length).Select(x => new Is())).ToArray();
                // Eski sürümün uzun, İngilizce bekleme notu
                if (v.Isler.Length > 1 && v.Isler[1].Durum == Durum.Sirada && v.Isler[1].Not.StartsWith("Facebook bu kadar ileriye")) v.Isler[1].Not = Gonderici.BeklemeYazisi(v);
                if (v.Isler.Length > 3 && v.Isler[3].Durum == Durum.Sirada && v.Isler[3].Not.StartsWith("Facebook bu kadar ileriye")) v.Isler[3].Not = Gonderici.BeklemeYazisi(v);
                foreach (var i in v.Isler) if (i.Yayin != null) i.Yayin = Yerel(i.Yayin.Value);
                foreach (var i in v.Isler)
                    if (i.Durum == Durum.Yukleniyor) { i.Durum = Durum.Belirsiz; i.Not = "Program yükleme sürerken kapanmış. Platformda kontrol edin."; }
            }
            foreach (var g in Gecmis) { g.Tarih = Yerel(g.Tarih); if (g.Platform == "Facebook") g.Platform = "Facebook:" + Ayar.FbSayfaId; }
            Ayar.FbTarih = Yerel(Ayar.FbTarih);
            SayfalariHatirla();
            SekmeleriHazirla();
            if (!Ayar.SayfaSekmeli && Ayar.FbSayfaId != "")
                SayfaSekmeleriniKur(new[] { Ayar.FbSayfaId, Ayar.FbSayfa2Id }.Where(x => x != "").ToList());
        }

        static DateTime Yerel(DateTime d) { return d.Kind == DateTimeKind.Utc ? d.ToLocalTime() : d; }

        T Oku<T>(string ad) where T : class
        {
            var y = Path.Combine(Klasor, ad);
            if (!File.Exists(y)) return null;
            try { return Json.Oku<T>(File.ReadAllText(y, Encoding.UTF8)); }
            catch { try { File.Copy(y, y + ".bozuk", true); } catch { } return null; }
        }

        void Yaz(string ad, object o)
        {
            var y = Path.Combine(Klasor, ad);
            File.WriteAllText(y + ".yeni", Json.Yaz(o), Encoding.UTF8);
            if (File.Exists(y)) File.Replace(y + ".yeni", y, null); else File.Move(y + ".yeni", y);
        }

        public void Kaydet()
        {
            lock (Kilit) { try { Yaz("ayar.json", Ayar); Yaz("liste.json", Videolar); Yaz("gecmis.json", Gecmis); } catch { } }
        }

        // Dosyanın boyu, başı ve sonu: adı ya da yeri değişse de aynı video tanınır
        public static string ParmakIzi(string dosya)
        {
            using (var f = File.OpenRead(dosya))
            using (var h = SHA256.Create())
            {
                var ms = new MemoryStream();
                var t = new byte[1 << 20];
                int n = f.Read(t, 0, t.Length); ms.Write(t, 0, n);
                if (f.Length > t.Length) { f.Position = Math.Max(t.Length, f.Length - t.Length); n = f.Read(t, 0, t.Length); ms.Write(t, 0, n); }
                return f.Length + "-" + BitConverter.ToString(h.ComputeHash(ms.ToArray())).Replace("-", "");
            }
        }

        // Ekranda görünen ad
        public string Ad(int p, string sayfa)
        {
            var s = p == 1 && Ayar.Sayfalar.Count > 1 && sayfa != "" ? Sayfa(sayfa) : null;
            return s == null ? Ad(p) : s.Ad;
        }

        public string Ad(int p)
        {
            if (p == 0) return "YouTube";
            return p == 1 ? "Facebook" : "Instagram";
        }

        // Geçmişte Facebook her Sayfa için ayrı tutulur
        public string Anahtar(int p) { return Anahtar(p, Ayar.FbSayfaId); }
        public static string Anahtar(int p, string sayfa) { return p == 1 ? "Facebook:" + sayfa : p == 0 ? "YouTube" : "Instagram"; }

        // Seçili Sayfaların bilgileri saklanır: sekme değişse de sıradaki videolar doğru Sayfaya gider
        public void SayfalariHatirla()
        {
            var a = Ayar;
            if (a.FbSayfaId != "") a.Sayfalar[a.FbSayfaId] = new SayfaBilgi { Ad = a.FbSayfaAd, Jeton = a.FbSayfaJeton, IgId = a.IgId, IgAd = a.IgAd };
            if (a.FbSayfa2Id != "")
            {
                SayfaBilgi eski; a.Sayfalar.TryGetValue(a.FbSayfa2Id, out eski);
                a.Sayfalar[a.FbSayfa2Id] = new SayfaBilgi { Ad = a.FbSayfa2Ad, Jeton = a.FbSayfa2Jeton, IgId = eski == null ? "" : eski.IgId, IgAd = eski == null ? "" : eski.IgAd };
            }
        }

        public SayfaBilgi Sayfa(string kimlik)
        {
            SayfaBilgi s;
            return Ayar.Sayfalar.TryGetValue(kimlik, out s) ? s : null;
        }

        // ---- Sekmeler: her sekme (Video.Preset) ayrı bir liste ve bir Facebook Sayfası ----
        static string BosAd(List<string> adlar)
        {
            int n = 1;
            while (adlar.Contains("Yükleme " + n)) n++;
            return "Yükleme " + n;
        }

        // Eski liste ve preset'ler sekme olur
        void SekmeleriHazirla()
        {
            var a = Ayar;
            var adlar = a.Sekmeler.Concat(a.Presetler.Keys).Concat(Videolar.Select(v => v.Preset)).Concat(new[] { a.Preset }).Distinct().ToList();
            if (adlar.Contains(""))
            {
                if (adlar.Count == 1 || Videolar.Any(v => v.Preset == "")) { var yeni = BosAd(adlar); Degistir("", yeni); adlar[adlar.IndexOf("")] = yeni; }
                else adlar.Remove("");
            }
            // Facebook bağlanmadan önce iki boş sekme; bağlanınca her Sayfaya bir sekme
            while (adlar.Count < (a.SayfaSekmeli ? 1 : 2)) adlar.Add(BosAd(adlar));
            a.Sekmeler = adlar;
            if (!adlar.Contains(a.Preset)) PresetAc(adlar[0]);
            a.Presetler.Remove("");
        }

        public string SekmeSayfasi(string ad)
        {
            PresetBilgi b;
            return Ayar.Presetler.TryGetValue(ad, out b) ? b.Sayfa1 : "";
        }

        void SayfaAta(string ad, string sayfa) { Ayar.Presetler[ad] = new PresetBilgi { Sayfa1 = sayfa }; }

        // Açık sekmenin Sayfası "seçili Sayfa" olur
        void SayfaYukle(string kimlik)
        {
            var a = Ayar;
            var s = Sayfa(kimlik);
            a.FbSayfaId = s == null ? "" : kimlik; a.FbSayfaAd = s == null ? "" : s.Ad; a.FbSayfaJeton = s == null ? "" : s.Jeton;
            a.IgId = s == null ? "" : s.IgId; a.IgAd = s == null ? "" : s.IgAd;
            a.FbSayfa2Id = a.FbSayfa2Ad = a.FbSayfa2Jeton = "";
        }

        // Kendiliğinden verilmiş adı taşıyan, videosu olmayan sekme
        bool BosSekme(string ad) { return Regex.IsMatch(ad, @"^Yükleme \d+$") && !Videolar.Any(v => v.Preset == ad); }

        string SayfaninSekmeAdi(string sayfa, string simdiki)
        {
            var s = Sayfa(sayfa);
            var ad = s == null || s.Ad == "" ? "Sayfa" : s.Ad;
            var yeni = ad;
            for (int n = 2; yeni != simdiki && Ayar.Sekmeler.Contains(yeni); n++) yeni = ad + " " + n;
            return yeni;
        }

        // Sekmeye Sayfasını verir; adı kendiliğinden verilmişse Sayfanın adı olur
        string SayfaSekmesiYap(string sekme, string sayfa)
        {
            var ad = sekme;
            if (ad == null) Ayar.Sekmeler.Add(ad = SayfaninSekmeAdi(sayfa, null));
            else if (Regex.IsMatch(ad, @"^Yükleme \d+$"))
            {
                var yeni = SayfaninSekmeAdi(sayfa, ad);
                Ayar.Sekmeler[Ayar.Sekmeler.IndexOf(ad)] = yeni; Degistir(ad, yeni); ad = yeni;
            }
            SayfaAta(ad, sayfa);
            return ad;
        }

        string SekmeBul(string sayfa)
        {
            return Ayar.Sekmeler.FirstOrDefault(x => SekmeSayfasi(x) == sayfa)
                ?? SayfaSekmesiYap(Ayar.Sekmeler.FirstOrDefault(x => SekmeSayfasi(x) == "" && BosSekme(x)), sayfa);
        }

        // Her Facebook Sayfasına bir sekme
        public void SayfaSekmeleriniKur(List<string> sayfalar)
        {
            if (sayfalar.Count == 0) return;
            lock (Kilit)
            {
                var a = Ayar;
                if (!a.SayfaSekmeli) { IkiKutuyuTasi(sayfalar[0]); a.SayfaSekmeli = true; }
                foreach (var s in sayfalar) SekmeBul(s);
                foreach (var ad in a.Sekmeler.ToList())
                {
                    if (SekmeSayfasi(ad) != "") continue;
                    if (BosSekme(ad)) { a.Sekmeler.Remove(ad); a.Presetler.Remove(ad); }
                    else SayfaSekmesiYap(ad, sayfalar[0]);
                }
                if (!a.Sekmeler.Contains(a.Preset)) a.Preset = a.Sekmeler[0];
                SayfaYukle(SekmeSayfasi(a.Preset));
            }
        }

        // v13'e kadar video başına iki Facebook kutusu vardı: her video, Sayfasının sekmesine taşınır.
        // İki Sayfaya birden giden video iki sekmede de yer alır; yükleme durumları korunur
        void IkiKutuyuTasi(string ilkSayfa)
        {
            var a = Ayar;
            string g1 = a.FbSayfaId, g2 = a.FbSayfa2Id, acik = a.Preset;
            var isler = new List<KeyValuePair<Video, List<Tuple<string, bool, Is>>>>();
            foreach (var ad in a.Sekmeler.ToList())
            {
                PresetBilgi b; a.Presetler.TryGetValue(ad, out b);
                string p1 = ad == acik || b == null || b.Sayfa1 == "" ? g1 : b.Sayfa1, p2 = ad == acik || b == null ? g2 : b.Sayfa2;
                if (p1 == "") p1 = ilkSayfa;
                if (BosSekme(ad)) { a.Presetler.Remove(ad); continue; }   // Sayfasını sonra alır
                var sayac = new Dictionary<string, int>();
                foreach (var v in Videolar.Where(x => x.Preset == ad))
                {
                    var hedef = new List<Tuple<string, bool, Is>>();
                    var i1 = v.Isler[1];
                    var i2 = v.Isler.Length > 3 ? v.Isler[3] : new Is();
                    if (v.Fb || i1.Durum != Durum.Yok) hedef.Add(Tuple.Create(i1.Sayfa != "" ? i1.Sayfa : p1, v.Fb, i1));
                    var s2 = i2.Sayfa != "" ? i2.Sayfa : p2;
                    if ((v.Fb2 || i2.Durum != Durum.Yok) && s2 != "" && !hedef.Any(h => h.Item1 == s2)) hedef.Add(Tuple.Create(s2, v.Fb2, i2));
                    foreach (var h in hedef) { int n; sayac.TryGetValue(h.Item1, out n); sayac[h.Item1] = n + 1; }
                    isler.Add(new KeyValuePair<Video, List<Tuple<string, bool, Is>>>(v, hedef));
                }
                int en; sayac.TryGetValue(p1, out en);
                var secilen = p1;
                foreach (var k in sayac) if (k.Value > en) { secilen = k.Key; en = k.Value; }
                SayfaSekmesiYap(ad, secilen);
            }
            foreach (var x in isler)
            {
                var v = x.Key; var hedef = x.Value;
                var kendi = hedef.FirstOrDefault(h => h.Item1 == SekmeSayfasi(v.Preset));
                v.Fb = false; v.Fb2 = false;
                v.Isler = new[] { v.Isler[0], new Is(), v.Isler[2] };
                bool tasinabilir = kendi == null;
                if (kendi != null) { v.Fb = kendi.Item2; v.Isler[1] = kendi.Item3; }
                foreach (var h in hedef)
                {
                    if (h == kendi) continue;
                    var ad = SekmeBul(h.Item1);
                    if (tasinabilir) { v.Preset = ad; v.Fb = h.Item2; v.Isler[1] = h.Item3; tasinabilir = false; continue; }
                    var kopya = new Video { Dosya = v.Dosya, Baslik = v.Baslik, Aciklama = v.Aciklama, ListeId = v.ListeId, Parmak = v.Parmak, Zaman = v.Zaman, Preset = ad, Fb = h.Item2 };
                    kopya.Isler[1] = h.Item3;
                    Videolar.Add(kopya);
                }
            }
        }

        void Degistir(string eski, string yeni)
        {
            foreach (var v in Videolar) if (v.Preset == eski) v.Preset = yeni;
            PresetBilgi b;
            if (Ayar.Presetler.TryGetValue(eski, out b)) { Ayar.Presetler.Remove(eski); Ayar.Presetler[yeni] = b; }
            if (Ayar.Preset == eski) Ayar.Preset = yeni;
        }

        // false: bu adda başka sekme var
        public bool SekmeAdi(string eski, string yeni)
        {
            lock (Kilit)
            {
                if (eski == yeni) return true;
                int i = Ayar.Sekmeler.IndexOf(eski);
                if (i < 0 || yeni == "" || Ayar.Sekmeler.Contains(yeni)) return false;
                Degistir(eski, yeni);
                Ayar.Sekmeler[i] = yeni;
                return true;
            }
        }

        public string SekmeEkle(string sayfa = "")
        {
            lock (Kilit) { var ad = BosAd(Ayar.Sekmeler); Ayar.Sekmeler.Add(ad); if (sayfa != "") SayfaAta(ad, sayfa); return ad; }
        }

        public void PresetAc(string ad)
        {
            lock (Kilit)
            {
                Ayar.Preset = ad;
                if (Ayar.SayfaSekmeli) SayfaYukle(SekmeSayfasi(ad));
            }
        }

        public Gecmis Yuklenmis(Video v, int p)
        {
            var k = Anahtar(p);
            lock (Kilit) return Gecmis.LastOrDefault(g => g.Parmak == v.Parmak && g.Platform == k);
        }
    }

    // ================= Sıra: program açık kaldıkça sırası gelenleri gönderir =================
    public class Gonderici
    {
        readonly Depo depo;
        public Action Degisti = () => { };
        public Action<Video, int> Bitti = (v, p) => { };
        public volatile bool Dur;
        public volatile bool Calisiyor;
        Thread t;
        public static int Aralik = 2000;

        public Gonderici(Depo d) { depo = d; }

        public void Baslat()
        {
            t = new Thread(() => { while (!Dur) { if (!Tur()) Thread.Sleep(Aralik); } }) { IsBackground = true };
            t.Start();
        }

        // Facebook 6 aya kadar denenir; reddederse 29 güne düşülür. Daha ilerisi programda bekler
        public static readonly TimeSpan FbKisa = TimeSpan.FromDays(29), FbUzun = TimeSpan.FromDays(179), FbEnErken = TimeSpan.FromMinutes(11), Gecikme = TimeSpan.FromMinutes(10);

        // Şimdi gönderilecek mi?
        public static bool Hazir(Video v, int p, DateTime simdi, bool kisa = false)
        {
            var kalan = v.Zaman - simdi;
            if (p == 0) return true;                                                  // YouTube kendisi planlar
            if (p == 1) return kalan <= TimeSpan.Zero || kalan > FbEnErken && kalan <= (kisa ? FbKisa : FbUzun);
            return kalan <= TimeSpan.Zero;                                            // Instagram'da planlama yok
        }

        public static bool Kacti(Video v, int p, DateTime simdi) { return !v.Isler[p].HemenOk && simdi - v.Zaman > Gecikme; }

        // Bir iş yapar; yaptıysa true
        public bool Tur()
        {
            Video video = null; int p = 0; bool kacti = false;
            lock (depo.Kilit)
            {
                foreach (var v in depo.Videolar.OrderBy(x => x.Zaman))
                {
                    for (int i = 0; i < Video.Adet && video == null; i++)
                    {
                        if (v.Isler[i].Durum != Durum.Sirada) continue;
                        if (Kacti(v, i, DateTime.Now)) { v.Isler[i].Durum = Durum.Kacti; kacti = true; }
                        else if (Hazir(v, i, DateTime.Now, depo.Ayar.FbUzunOlmaz)) { video = v; p = i; }
                    }
                    if (video != null) break;
                }
                // Seçimle aynı kilitte: "durdur" bu işi de görsün
                if (video != null) { Http.Kes = false; video.Isler[p].Durum = Durum.Yukleniyor; }
            }
            if (kacti) { depo.Kaydet(); Degisti(); }
            if (video == null) return false;
            Gonder(video, p);
            return true;
        }

        // Süren yüklemeyi keser, sıradakileri iptal eder. Kutu işaretleri kalır.
        public void Durdur()
        {
            lock (depo.Kilit)
                foreach (var v in depo.Videolar)
                    for (int i = 0; i < Video.Adet; i++)
                    {
                        if (v.Isler[i].Durum == Durum.Yukleniyor) Http.Kes = true;
                        else if (v.Isler[i].Durum == Durum.Sirada) v.Isler[i] = new Is();
                    }
            depo.Kaydet(); Degisti();
        }

        void Gonder(Video v, int p)
        {
            var s = v.Isler[p];
            Calisiyor = true;
            s.Durum = Durum.Yukleniyor; s.Yuzde = 0; s.Not = "";
            depo.Kaydet(); Degisti();
            int son = -1;
            Action<int> yuzde = y => { if (y != son) { son = y; s.Yuzde = y; Degisti(); } };
            try
            {
                var a = depo.Ayar;
                if (!File.Exists(v.Dosya)) throw new Exception("Video dosyası bulunamadı: " + v.Dosya);
                var zaman = v.Zaman;
                bool planli = zaman > DateTime.Now.AddMinutes(1);
                if (p == 0)
                {
                    s.VideoId = YouTube.Gonder(a, v.Dosya, v.Baslik, v.Aciklama, zaman, yuzde, () => Dur);
                    Kayit(v, p, s.VideoId);
                    if (!string.IsNullOrEmpty(v.ListeId))
                        try { YouTube.ListeyeEkle(a, v.ListeId, s.VideoId); }
                        catch (Exception ex) { s.Not = "Video yüklendi ama oynatma listesine eklenemedi: " + ex.Message; }
                }
                else if (p == 1)
                {
                    if (s.Sayfa == "") s.Sayfa = SekmeliSayfa(v);
                    var b = depo.Sayfa(s.Sayfa);
                    string jeton = b != null ? b.Jeton : a.FbSayfaJeton;
                    s.VideoId = Meta.FacebookGonder(a, s.Sayfa, jeton, v.Dosya, v.Baslik, v.Aciklama, planli ? (DateTime?)zaman : null, yuzde);
                    Kayit(v, p, s.VideoId);
                }
                else
                {
                    var b = s.Sayfa == "" ? null : depo.Sayfa(s.Sayfa);
                    s.VideoId = Meta.InstagramGonder(b == null ? a.IgId : b.IgId, b == null ? a.FbSayfaJeton : b.Jeton, v.Dosya, InstagramYazisi(v), yuzde, () => Dur || Http.Kes);
                    Kayit(v, p, s.VideoId);
                }
                if (s.Not == "") s.Not = planli && p != 2 ? "Planlandı" : "Yayınlandı";
                s.Yayin = planli && p != 2 ? zaman : DateTime.Now;
                s.Yuzde = 100; s.Durum = Durum.Tamam;
            }
            catch (BelirsizHata ex) { s.Durum = Durum.Belirsiz; s.Not = ex.Message; }
            catch (PlanRed)
            {
                depo.Ayar.FbUzunOlmaz = true;
                s.Durum = Durum.Sirada; s.Not = BeklemeYazisi(v);
            }
            catch (Exception ex)
            {
                if (Http.Kes)
                {
                    // Durduruldu: hiç gönderilmemiş sayılır
                    Http.Kes = false; Calisiyor = false;
                    lock (depo.Kilit) v.Isler[p] = new Is { Not = "Durduruldu" };
                    depo.Kaydet(); Degisti();
                    return;
                }
                s.Durum = Durum.Hata; s.Not = ex.Message;
            }
            Calisiyor = false;
            depo.Kaydet(); Degisti(); Bitti(v, p);
        }

        string SekmeliSayfa(Video v) { var s = depo.SekmeSayfasi(v.Preset); return s != "" ? s : depo.Ayar.FbSayfaId; }

        // Facebook'un reddettiği ileri tarih: video programda bekler
        public static string BeklemeYazisi(Video v) { return "Sırada: " + (v.Zaman - FbKisa).ToString("dd.MM.yyyy") + " tarihinde gönderilecek"; }

        // Yükleme bitince alttaki satırda yazan cümle
        public static string BittiYazisi(Is s, string yer, string dosya)
        {
            if (s.Durum == Durum.Tamam && s.Not == "Planlandı" && s.Yayin != null)
                return "✓ Yüklendi, " + s.Yayin.Value.ToString("dd.MM.yyyy HH:mm") + "'" + SaatEki(s.Yayin.Value) + " yayınlanacak. " + yer + ": " + dosya;
            if (s.Durum == Durum.Tamam && s.Not == "Yayınlandı") return "✓ Yayınlandı. " + yer + ": " + dosya;
            return yer + ": " + dosya + " — " + (s.Durum == Durum.Tamam || s.Durum == Durum.Sirada ? s.Not : "hata: " + s.Not);
        }

        // "19:00'da", "18:00'de": son okunan sayıya göre ek
        static string SaatEki(DateTime t)
        {
            int n = t.Minute != 0 ? t.Minute : t.Hour;
            if (n % 10 != 0) return new[] { "de", "de", "te", "te", "te", "da", "de", "de", "da" }[n % 10 - 1];
            return new[] { "da", "da", "de", "da", "ta", "de" }[n / 10];
        }

        public static string InstagramYazisi(Video v) { return (v.Baslik + "\n\n" + v.Aciklama).Trim(); }

        void Kayit(Video v, int p, string id)
        {
            lock (depo.Kilit) depo.Gecmis.Add(new Gecmis { Parmak = v.Parmak, Platform = Depo.Anahtar(p, v.Isler[p].Sayfa == "" ? SekmeliSayfa(v) : v.Isler[p].Sayfa), VideoId = id, Tarih = DateTime.Now });
        }
    }

    // ================= Platformda zaten olanlar =================
    public static class Yuklu
    {
        // Başlık, dosya adı ya da (Facebook / Instagram'da) yazı aynıysa o video zaten yüklüdür
        public static PlatformVideo Bul(Video v, int p, List<PlatformVideo> l)
        {
            string baslik = Dosyalar.Sade(v.Baslik), dosya = Dosyalar.Sade(Path.GetFileNameWithoutExtension(v.Dosya)), aciklama = Dosyalar.Sade(v.Aciklama), yazi = Dosyalar.Sade(Gonderici.InstagramYazisi(v));
            return l.FirstOrDefault(x =>
            {
                var xb = Dosyalar.Sade(x.Baslik);
                if (xb != "" && (xb == baslik || xb == dosya)) return true;
                if (p == 0) return x.Dosya != "" && Dosyalar.Sade(Path.GetFileNameWithoutExtension(x.Dosya)) == dosya;
                var xy = Dosyalar.Sade(x.Yazi);
                if (p == 2) return xy != "" && (xy == yazi || Dosyalar.Sade(x.Yazi.Split('\n')[0]) == baslik && baslik != "");
                return xb == "" && xy != "" && xy == aciklama;
            });
        }
    }

    // ================= Word ve Excel =================
    public class Eslesme { public Video Video; public string Baslik, Aciklama, Not, Etiket; public DateTime? Tarih; public TimeSpan? Saat; }
    public class WordSatiri { public string Yazi, Stil, Liste; }

    public static class Dosyalar
    {
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        public static readonly string[] VideoUzantilari = { ".mp4", ".mov", ".m4v", ".avi", ".mkv", ".wmv", ".webm", ".mpg", ".mpeg" };

        // Karşılaştırma için sade ad: küçük harf, Türkçe harfsiz, yalnız harf ve rakam
        public static string Sade(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in (s ?? "").ToLower(Tr))
            {
                char c = ch == 'ç' ? 'c' : ch == 'ğ' ? 'g' : ch == 'ı' ? 'i' : ch == 'ö' ? 'o' : ch == 'ş' ? 's' : ch == 'ü' ? 'u' : ch;
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        static string UzantisizAd(string s)
        {
            var e = Path.GetExtension(s.Trim());
            return VideoUzantilari.Contains(e.ToLowerInvariant()) ? s.Trim().Substring(0, s.Trim().Length - e.Length) : s.Trim();
        }

        // Satır bir videonun adıysa o video
        static Video AdiOlan(string satir, List<Video> videolar)
        {
            var s = Regex.Replace(satir.Trim(), @"^(video|dosya)(\s*adı)?\s*[:\-]\s*", "", RegexOptions.IgnoreCase).TrimEnd(':', ' ');
            var k = Sade(UzantisizAd(s));
            if (k.Length == 0) return null;
            return videolar.FirstOrDefault(v => Sade(Path.GetFileNameWithoutExtension(v.Dosya)) == k);
        }

        static XmlDocument Xml(ZipArchive z, string ad)
        {
            var g = z.GetEntry(ad);
            if (g == null) return null;
            var x = new XmlDocument { XmlResolver = null };
            using (var s = g.Open()) x.Load(s);
            return x;
        }

        static ZipArchive Ac(string dosya)
        {
            var ms = new MemoryStream();
            using (var f = new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) f.CopyTo(ms);
            ms.Position = 0;
            return new ZipArchive(ms, ZipArchiveMode.Read);
        }

        static IEnumerable<XmlElement> Alt(XmlNode n, string ad) { return n.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == ad); }
        static IEnumerable<XmlElement> Tum(XmlNode n, string ad) { return ((XmlElement)n).GetElementsByTagName("*").OfType<XmlElement>().Where(e => e.LocalName == ad); }

        static string Paragraf(XmlElement p)
        {
            var sb = new StringBuilder();
            foreach (var e in p.GetElementsByTagName("*").OfType<XmlElement>())
                if (e.LocalName == "t") sb.Append(e.InnerText);
                else if (e.LocalName == "tab" && e.ParentNode.LocalName == "r") sb.Append('\t');
                else if (e.LocalName == "br" || e.LocalName == "cr") sb.Append('\n');
            return sb.ToString();
        }

        // Word'de tablo varsa satırlardan okunur; yoksa boş liste döner ve kullanıcı başlık satırını seçer
        public static List<Eslesme> WordTablosu(string dosya, List<Video> videolar, out string yontem)
        {
            var satirlar = new List<string[]>();
            foreach (var tbl in Alt(WordGovdesi(dosya), "tbl"))
                foreach (var tr in Alt(tbl, "tr"))
                    satirlar.Add(Alt(tr, "tc").Select(tc => string.Join("\n", Tum(tc, "p").Select(Paragraf)).Trim()).ToArray());
            yontem = "";
            if (satirlar.Count < 2) return new List<Eslesme>();
            var t = Tablo(satirlar, videolar, false, out yontem);
            yontem = "Word tablosu: " + yontem;
            return t;
        }

        static XmlElement WordGovdesi(string dosya)
        {
            XmlDocument x;
            using (var z = Ac(dosya)) x = Xml(z, "word/document.xml");
            if (x == null) throw new Exception("Bu dosya bir Word (.docx) dosyası değil.");
            return Tum(x.DocumentElement, "body").First();
        }

        static string Ozellik(XmlElement p, string ad) { return Tum(p, ad).Select(s => s.GetAttribute("val", s.NamespaceURI)).FirstOrDefault() ?? ""; }

        // Word'ün dolu satırları
        public static List<WordSatiri> WordSatirlari(string dosya)
        {
            var l = new List<WordSatiri>();
            foreach (var p in Alt(WordGovdesi(dosya), "p"))
                l.Add(new WordSatiri { Yazi = Paragraf(p).Trim(), Stil = Ozellik(p, "pStyle"), Liste = Ozellik(p, "numId") == "" || Ozellik(p, "numId") == "0" ? "" : Ozellik(p, "numId") + "." + Ozellik(p, "ilvl") });
            return l.Where(s => s.Yazi != "").ToList();
        }

        const string Numara = @"^\s*((video|bölüm|teil)\s*\d+\s*[:\.\)\-–]?|\d+\s*[\.\)\-])\s*";
        static bool Numarali(WordSatiri s) { return Regex.IsMatch(s.Yazi, Numara, RegexOptions.IgnoreCase) && s.Yazi.Length <= 200; }

        // Seçilen ilk başlığa benzeyen sonraki satırlar (numaralı ya da aynı biçimli)
        public static List<int> Basliklar(List<WordSatiri> l, int ilk)
        {
            var sonuc = new List<int> { ilk };
            var b = l[ilk];
            bool numarali = b.Liste != "" || Numarali(b);
            for (int i = ilk + 1; i < l.Count; i++)
            {
                var s = l[i];
                // Noktayla biten "8. Bölümde …" gibi satırlar cümledir, başlık değil
                if (numarali ? b.Liste != "" && s.Liste == b.Liste || Numarali(s) && !s.Yazi.TrimEnd().EndsWith(".") : b.Stil != "" && s.Stil == b.Stil && s.Yazi.Length <= 200) sonuc.Add(i);
            }
            return sonuc;
        }

        // "3. Bölüm", "Teil 3" gibi bölüm numarası
        static int? BolumNo(string s)
        {
            var m = Regex.Matches(s ?? "", @"(?<!\d)(\d{1,4})\s*\.?\s*(?:bölüm|bolum|teil|video|part)(?!\p{L})|(?<!\p{L})(?:bölüm|bolum|teil|video|part)[\s_\-]*(\d{1,4})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Count == 0) return null;
            var son = m[m.Count - 1];
            return int.Parse(son.Groups[1].Success ? son.Groups[1].Value : son.Groups[2].Value);
        }
        static int? BastakiNo(string s)
        {
            var m = Regex.Match(s ?? "", @"^\s*(\d{1,4})(?!\d)");
            return m.Success ? (int?)int.Parse(m.Groups[1].Value) : null;
        }

        // Excel'in bütün tarihli satırları; hangi videoya gideceği tabloda seçilir
        public static List<Eslesme> ExcelSecenekleri(string dosya, int sayfaNo, int ilkSatir, out int satirSayisi)
        {
            satirSayisi = ExcelSatirlari(dosya, sayfaNo).Count;
            string y;
            return Excel(dosya, Enumerable.Range(0, satirSayisi).Select(i => new Video()).ToList(), out y, sayfaNo, ilkSatir)
                .Where(e => e.Tarih != null || e.Saat != null).ToList();
        }

        // Her video için başlık sırası (yoksa -1). Önce numara, numarasızlarda ad ("Giriş"); sıraya göre dağıtılmaz
        public static int[] NumarayaGore(IList<string> videoAdlari, IList<string> basliklar)
        {
            var sonuc = Enumerable.Repeat(-1, videoAdlari.Count).ToArray();
            var vn = videoAdlari.Select(BolumNo).ToList();
            if (vn.All(x => x == null)) vn = videoAdlari.Select(BastakiNo).ToList();
            var bn = basliklar.Select(BolumNo).ToList();
            if (bn.All(x => x == null)) bn = basliklar.Select(BastakiNo).ToList();
            var kullanilan = new HashSet<int>();
            for (int v = 0; v < sonuc.Length; v++)
                for (int b = 0; vn[v] != null && b < bn.Count; b++)
                    if (bn[b] == vn[v] && kullanilan.Add(b)) { sonuc[v] = b; break; }
            for (int b = 0; b < bn.Count; b++)
            {
                if (bn[b] != null || kullanilan.Contains(b)) continue;
                var son = Sade(Regex.Split(basliklar[b] ?? "", @"\s[\-–—]\s").Last());
                if (son.Length < 4) continue;
                for (int v = 0; v < sonuc.Length; v++)
                    if (sonuc[v] < 0 && vn[v] == null && Sade(videoAdlari[v]).Contains(son)) { sonuc[v] = b; kullanilan.Add(b); break; }
            }
            return sonuc;
        }

        // İşaretli her başlık sıradaki videoya; altındaki satırlar açıklama
        public static List<Eslesme> Bolumle(List<WordSatiri> l, IList<int> basliklar, List<Video> videolar)
        {
            var sira = basliklar.OrderBy(i => i).ToList();
            var sonuc = new List<Eslesme>();
            for (int n = 0; n < sira.Count && n < videolar.Count; n++)
            {
                int son = n + 1 < sira.Count ? sira[n + 1] : l.Count;
                var e = Blok(videolar[n], l.Skip(sira[n] + 1).Take(son - sira[n] - 1).Select(s => s.Yazi).ToList());
                if (e.Baslik == null) e.Baslik = Regex.Replace(l[sira[n]].Yazi.Replace("\n", " "), Numara, "", RegexOptions.IgnoreCase).Trim();
                sonuc.Add(e);
            }
            return sonuc;
        }

        static Eslesme Blok(Video v, List<string> satirlar)
        {
            var e = new Eslesme { Video = v };
            var aciklama = new List<string>();
            foreach (var s in satirlar)
            {
                var m = Regex.Match(s, @"^\s*(başlık|title)\s*[:\-]\s*(.+)$", RegexOptions.IgnoreCase);
                if (m.Success && e.Baslik == null) e.Baslik = m.Groups[2].Value.Trim();
                else aciklama.Add(Regex.Replace(s, @"^\s*(açıklama|description)\s*[:\-]\s*", "", RegexOptions.IgnoreCase));
            }
            var metin = string.Join("\n", aciklama).Trim();
            if (metin != "") e.Aciklama = metin;
            return e;
        }

        // İlk sayfanın hücreleri; tarih ya da saat biçimli sayılar "#T<sayı>" olarak işaretlenir
        public static List<string[]> ExcelSatirlari(string dosya, int sayfaNo = 0)
        {
            using (var z = Ac(dosya))
            {
                var ortak = new List<string>();
                var x = Xml(z, "xl/sharedStrings.xml");
                if (x != null) foreach (var si in Alt(x.DocumentElement, "si")) ortak.Add(string.Concat(Tum(si, "t").Where(t => t.ParentNode.LocalName != "rPh").Select(t => t.InnerText)));
                var tarihStil = new List<bool>();
                x = Xml(z, "xl/styles.xml");
                if (x != null)
                {
                    var ozel = Tum(x.DocumentElement, "numFmt").ToDictionary(n => n.GetAttribute("numFmtId"), n => Regex.Replace(n.GetAttribute("formatCode"), "\"[^\"]*\"|\\[[^\\]]*\\]|\\\\.", ""));
                    foreach (var xfs in Alt(x.DocumentElement, "cellXfs"))
                        foreach (var xf in Alt(xfs, "xf"))
                        {
                            var id = xf.GetAttribute("numFmtId"); int n; int.TryParse(id, out n);
                            string kod;
                            tarihStil.Add(n >= 14 && n <= 22 || n >= 45 && n <= 47 || ozel.TryGetValue(id, out kod) && Regex.IsMatch(kod, "[dyhs]|m{1,4}[-/ .]", RegexOptions.IgnoreCase));
                        }
                }
                // Seçilen sayfa
                string sayfa = "xl/worksheets/sheet" + (sayfaNo + 1) + ".xml";
                var wb = Xml(z, "xl/workbook.xml"); var rel = Xml(z, "xl/_rels/workbook.xml.rels");
                if (wb != null && rel != null)
                {
                    var s1 = Tum(wb.DocumentElement, "sheet").ElementAtOrDefault(sayfaNo);
                    if (s1 != null)
                    {
                        var rid = s1.GetAttribute("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
                        var r = Tum(rel.DocumentElement, "Relationship").FirstOrDefault(n => n.GetAttribute("Id") == rid);
                        if (r != null) { var h = r.GetAttribute("Target"); sayfa = h.StartsWith("/") ? h.Substring(1) : "xl/" + h; }
                    }
                }
                x = Xml(z, sayfa);
                if (x == null) throw new Exception("Bu dosya bir Excel (.xlsx) dosyası değil.");
                var satirlar = new List<string[]>();
                foreach (var row in Tum(x.DocumentElement, "row"))
                {
                    var h = new List<string>();
                    foreach (var c in Alt(row, "c"))
                    {
                        int sutun = 0;
                        foreach (var ch in c.GetAttribute("r").TakeWhile(char.IsLetter)) sutun = sutun * 26 + (ch - 'A' + 1);
                        while (sutun > 0 && h.Count < sutun - 1) h.Add("");
                        var tur = c.GetAttribute("t");
                        var d = Alt(c, "v").Select(v => v.InnerText).FirstOrDefault() ?? "";
                        if (tur == "s") { int i; d = int.TryParse(d, out i) && i < ortak.Count ? ortak[i] : ""; }
                        else if (tur == "inlineStr") d = string.Concat(Tum(c, "t").Select(t => t.InnerText));
                        else if (tur == "" && d != "") { int s; if (int.TryParse(c.GetAttribute("s"), out s) && s < tarihStil.Count && tarihStil[s]) d = "#T" + d; }
                        h.Add(d.Trim());
                    }
                    if (h.Any(y => y != "")) satirlar.Add(h.ToArray());
                }
                return satirlar;
            }
        }

        public static List<string> ExcelSayfalari(string dosya)
        {
            using (var z = Ac(dosya))
            {
                var wb = Xml(z, "xl/workbook.xml");
                return wb == null ? new List<string>() : Tum(wb.DocumentElement, "sheet").Select(s => s.GetAttribute("name")).ToList();
            }
        }

        // Türkiye yaz saati uygulamıyor (hep UTC+3); bilgisayarın saatine çevrilir
        public static DateTime TurkiyeSaati(DateTime t) { return DateTime.SpecifyKind(t.AddHours(-3), DateTimeKind.Utc).ToLocalTime(); }

        // Tarihi olan satırlar: satır numarası ve ekranda gösterilecek yazı (başlangıç seçimi için)
        public static List<KeyValuePair<int, string>> ExcelTarihSatirlari(string dosya, int sayfaNo = 0)
        {
            var satirlar = ExcelSatirlari(dosya, sayfaNo);
            var l = new List<KeyValuePair<int, string>>();
            for (int i = 0; i < satirlar.Count; i++)
            {
                DateTime? gun = null; TimeSpan? saat = null; var yazi = new List<string>();
                foreach (var h in satirlar[i])
                {
                    TimeSpan? s;
                    var t = Tarih(h, out s);
                    if (t != null && gun == null) gun = t;
                    if (s != null && saat == null) saat = s;
                    if (t == null && s == null && h != "" && !h.StartsWith("#T")) yazi.Add(h.Replace("\n", " "));
                }
                if (gun == null) continue;
                yazi.Add(gun.Value.ToString("dd.MM.yyyy"));
                if (saat != null) yazi.Add(saat.Value.ToString(@"hh\:mm"));
                l.Add(new KeyValuePair<int, string>(i, string.Join("  ·  ", yazi)));
            }
            return l;
        }

        // ilkSatir: tarihler bu satırdan başlayarak sırayla verilir (başlık satırları korunur)
        public static List<Eslesme> Excel(string dosya, List<Video> videolar, out string yontem, int sayfaNo = 0, int ilkSatir = -1)
        {
            var satirlar = ExcelSatirlari(dosya, sayfaNo);
            if (ilkSatir >= 0)
            {
                var tarihli = ExcelTarihSatirlari(dosya, sayfaNo);
                if (tarihli.Count > 0) satirlar = satirlar.Take(tarihli[0].Key).Concat(satirlar.Skip(ilkSatir)).ToList();
            }
            var t = Tablo(satirlar, videolar, true, out yontem);
            yontem = "Excel: " + yontem;
            // Saat sütununun başlığında "Türkiye" yazıyorsa saatler Türkiye saatidir
            if (satirlar.Take(5).Any(r => r.Any(h => Sade(h).Contains("turkiye") && Sade(h).Contains("saat"))))
                foreach (var e in t)
                    if (e.Tarih != null && e.Saat != null)
                    {
                        var tr = e.Tarih.Value + e.Saat.Value;
                        var yerel = TurkiyeSaati(tr);
                        e.Not = "Türkiye saati " + tr.ToString("dd.MM.yyyy HH:mm") + "; aşağıda bilgisayarınızın saati";
                        e.Tarih = yerel.Date; e.Saat = yerel.TimeOfDay;
                    }
            return t;
        }

        public static DateTime? Tarih(string s, out TimeSpan? saat)
        {
            saat = null;
            if (string.IsNullOrWhiteSpace(s)) return null;
            double n;
            if (s.StartsWith("#T") || Regex.IsMatch(s, @"^\d{5}(\.\d+)?$"))
            {
                if (!double.TryParse(s.Replace("#T", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return null;
                int dakika = (int)Math.Round((n - Math.Floor(n)) * 1440);
                if (dakika > 0 && dakika < 1440) saat = TimeSpan.FromMinutes(dakika);
                if (n < 1) return null;                       // yalnız saat
                if (n < 30000 || n > 80000) return null;
                return DateTime.FromOADate(Math.Floor(n));
            }
            var m = Regex.Match(s, @"(?<![\d])([01]?\d|2[0-3])[:]([0-5]\d)(?!\d)");
            if (m.Success) { saat = new TimeSpan(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0); s = s.Remove(m.Index, m.Length); }
            // gün.ay.yıl ya da yıl-ay-gün; "12 Mart 2027" gibi yazılar
            var a = Regex.Match(s, @"(\d{4})-(\d{1,2})-(\d{1,2})");
            var b = Regex.Match(s, @"(\d{1,2})[./-](\d{1,2})[./-](\d{4}|\d{2})");
            try
            {
                if (a.Success) return new DateTime(int.Parse(a.Groups[1].Value), int.Parse(a.Groups[2].Value), int.Parse(a.Groups[3].Value));
                if (b.Success)
                {
                    int y = int.Parse(b.Groups[3].Value); if (y < 100) y += 2000;
                    return new DateTime(y, int.Parse(b.Groups[2].Value), int.Parse(b.Groups[1].Value));
                }
            }
            catch (ArgumentOutOfRangeException) { return null; }
            DateTime d;
            if (Regex.IsMatch(s, @"\d{1,2}\s+\p{L}{3,}") && DateTime.TryParse(s, Tr, DateTimeStyles.None, out d)) return d.Date;
            return null;
        }

        // Sütunları başlıklarından, yoksa içeriğinden tanır
        static List<Eslesme> Tablo(List<string[]> satirlar, List<Video> videolar, bool excel, out string yontem)
        {
            yontem = "";
            var sonuc = new List<Eslesme>();
            if (satirlar.Count == 0) return sonuc;
            int sutunSayisi = satirlar.Max(s => s.Length);
            Func<string[], int, string> al = (s, i) => i >= 0 && i < s.Length ? s[i] : "";
            int ad = -1, tarih = -1, saat = -1, baslik = -1, aciklama = -1, baslikSatiri = -1;
            for (int r = 0; r < Math.Min(5, satirlar.Count) && baslikSatiri < 0; r++)
                for (int i = 0; i < satirlar[r].Length; i++)
                {
                    var k = Sade(satirlar[r][i]);
                    if (k.Length == 0 || k.Length > 30) continue;
                    if (ad < 0 && (k.Contains("dosya") || k == "video" || k == "videoadi")) ad = i;
                    else if (tarih < 0 && (k.Contains("tarih") || k.Contains("date"))) tarih = i;
                    else if (saat < 0 && (k.Contains("saat") || k.Contains("time"))) saat = i;
                    else if (baslik < 0 && (k.Contains("baslik") || k.Contains("title"))) baslik = i;
                    else if (aciklama < 0 && (k.Contains("aciklama") || k.Contains("description"))) aciklama = i;
                    else continue;
                    baslikSatiri = r;
                }
            var veri = satirlar.Skip(baslikSatiri + 1).ToList();
            TimeSpan? ts;
            if (ad < 0) ad = Enumerable.Range(0, sutunSayisi).Where(i => veri.Any(s => AdiOlan(al(s, i), videolar) != null)).DefaultIfEmpty(-1).First();
            if (tarih < 0 && excel) tarih = Enumerable.Range(0, sutunSayisi).Where(i => veri.Count(s => Tarih(al(s, i), out ts) != null) * 2 > veri.Count).DefaultIfEmpty(-1).First();
            if (tarih < 0 && baslik < 0 && aciklama < 0 && excel) return sonuc;

            bool adla = ad >= 0 && veri.Any(s => AdiOlan(al(s, ad), videolar) != null);
            if (!excel && !adla && aciklama < 0 && baslik < 0) return sonuc;
            yontem = adla ? "video adlarına göre" : "SIRAYLA (dosya adı sütunu yok; 1. satır 1. videoya) — kontrol edin";
            int sira = 0;
            foreach (var s in veri)
            {
                var v = adla ? AdiOlan(al(s, ad), videolar) : sira < videolar.Count ? videolar[sira] : null;
                sira++;
                if (v == null) continue;
                var e = new Eslesme { Video = v };
                TimeSpan? s1, s2;
                // Satırın adı ("Bölüm 01"): tarih ya da saat olmayan ilk yazı
                e.Etiket = s.FirstOrDefault(h => h != "" && !h.StartsWith("#T") && Tarih(h, out s1) == null && s1 == null);
                e.Tarih = Tarih(al(s, tarih), out s1);
                var st = al(s, saat);
                Tarih(st, out s2);
                if (s2 == null && st.StartsWith("#T0")) s2 = TimeSpan.Zero;
                double n;
                if (s2 == null && double.TryParse(st, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n > 0 && n < 1) s2 = TimeSpan.FromMinutes(Math.Round(n * 1440));
                e.Saat = s2 ?? s1;
                if (al(s, baslik) != "") e.Baslik = al(s, baslik);
                if (al(s, aciklama) != "") e.Aciklama = al(s, aciklama);
                if (e.Tarih != null || e.Saat != null || e.Baslik != null || e.Aciklama != null) sonuc.Add(e);
            }
            return sonuc;
        }
    }
}
