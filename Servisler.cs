// Technoscope Uploader — YouTube, Facebook, Instagram bağlantıları ve gönderim
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Technoscope
{
    public static class Json
    {
        static JavaScriptSerializer S { get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; } }
        public static string Yaz(object o) { return S.Serialize(o); }
        public static T Oku<T>(string s) { return S.Deserialize<T>(s); }
        public static Dictionary<string, object> Nesne(string s) { return S.DeserializeObject(s) as Dictionary<string, object> ?? new Dictionary<string, object>(); }

        // "a.b" yolundaki değer; yoksa null
        public static object Al(object o, string yol)
        {
            foreach (var k in yol.Split('.'))
            {
                var d = o as Dictionary<string, object>;
                object v;
                if (d == null || !d.TryGetValue(k, out v)) return null;
                o = v;
            }
            return o;
        }
        public static string Yazi(object o, string yol) { var v = Al(o, yol); return v == null ? null : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); }
        public static IEnumerable<object> Dizi(object o, string yol) { var v = Al(o, yol) as object[]; return v ?? new object[0]; }
    }

    public class Cevap
    {
        public int Kod; public string Govde = ""; public WebHeaderCollection Basliklar;
        public bool Tamam { get { return Kod >= 200 && Kod < 300; } }
        public Dictionary<string, object> Veri { get { try { return Json.Nesne(Govde); } catch { return new Dictionary<string, object>(); } } }
        public string Hata
        {
            get
            {
                var v = Veri;
                string m = Json.Yazi(v, "error.error_user_msg") ?? Json.Yazi(v, "error.message") ?? Json.Yazi(v, "error_description")
                    ?? Json.Yazi(v, "debug_info.message") ?? Json.Yazi(v, "error") ?? (Govde.Length > 300 ? Govde.Substring(0, 300) : Govde);
                return "(" + Kod + ") " + m;
            }
        }
        public Cevap Kontrol() { if (!Tamam) throw new Exception(Hata); return this; }
    }

    public static class Http
    {
        // govde: dosyadan "bas" konumundan "uzunluk" bayt, ya da hazır metin
        // "Yüklemeyi durdur": süren yükleme kesilir
        public static volatile bool Kes;
        public static void Kesildiyse() { if (Kes) throw new Exception("Yükleme durduruldu."); }

        public static Cevap Gonder(string metot, string adres, Dictionary<string, string> baslik = null, string tur = null, string metin = null,
            string dosya = null, long bas = 0, long uzunluk = 0, Action<long> ilerleme = null, byte[] ham = null)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            ServicePointManager.Expect100Continue = false;
            if (dosya != null || ham != null) Kesildiyse();
            var r = (HttpWebRequest)WebRequest.Create(adres);
            r.Method = metot;
            r.UserAgent = "Technoscope-Tools";
            r.AllowAutoRedirect = false;
            r.Timeout = dosya != null || ham != null ? Timeout.Infinite : 60000;
            r.ReadWriteTimeout = 120000;
            if (baslik != null) foreach (var b in baslik) r.Headers[b.Key] = b.Value;
            if (tur != null) r.ContentType = tur;
            try
            {
                if (dosya != null)
                {
                    r.AllowWriteStreamBuffering = false;
                    r.ContentLength = uzunluk;
                    using (var f = File.OpenRead(dosya))
                    using (var s = r.GetRequestStream())
                    {
                        f.Position = bas;
                        var tampon = new byte[65536]; long kalan = uzunluk, giden = 0;
                        while (kalan > 0)
                        {
                            int n = f.Read(tampon, 0, (int)Math.Min(tampon.Length, kalan));
                            if (n <= 0) throw new IOException("Dosya okunamadı.");
                            if (Kes) { r.Abort(); Kesildiyse(); }
                            s.Write(tampon, 0, n);
                            kalan -= n; giden += n;
                            if (ilerleme != null) ilerleme(bas + giden);
                        }
                    }
                }
                else if (metot != "GET")
                {
                    var b = ham ?? Encoding.UTF8.GetBytes(metin ?? "");
                    r.ContentLength = b.Length;
                    using (var s = r.GetRequestStream())
                        for (int i = 0; i < b.Length; i += 65536)
                        {
                            if (ham != null && Kes) { r.Abort(); Kesildiyse(); }
                            s.Write(b, i, Math.Min(65536, b.Length - i));
                        }
                }
                using (var y = (HttpWebResponse)r.GetResponse()) return Oku(y);
            }
            catch (WebException ex)
            {
                var y = ex.Response as HttpWebResponse;
                if (y == null) throw new IOException("Bağlantı hatası: " + ex.Message);
                using (y) return Oku(y);
            }
        }

        static Cevap Oku(HttpWebResponse y)
        {
            using (var s = new StreamReader(y.GetResponseStream(), Encoding.UTF8))
                return new Cevap { Kod = (int)y.StatusCode, Govde = s.ReadToEnd(), Basliklar = y.Headers };
        }

        public static string Form(params string[] ciftler)
        {
            var sb = new StringBuilder();
            for (int i = 0; i + 1 < ciftler.Length; i += 2)
            {
                if (ciftler[i + 1] == null) continue;
                if (sb.Length > 0) sb.Append('&');
                sb.Append(ciftler[i]).Append('=').Append(Kodla(ciftler[i + 1]));
            }
            return sb.ToString();
        }
        public static string Kodla(string s)
        {
            var sb = new StringBuilder();
            foreach (var b in Encoding.UTF8.GetBytes(s))
                if (b >= 'a' && b <= 'z' || b >= 'A' && b <= 'Z' || b >= '0' && b <= '9' || b == '-' || b == '_' || b == '.' || b == '~') sb.Append((char)b);
                else sb.Append('%').Append(b.ToString("X2"));
            return sb.ToString();
        }
        public const string FormTuru = "application/x-www-form-urlencoded";
    }

    // ================= YouTube =================
    public static class YouTube
    {
        public static string Api = "https://www.googleapis.com/youtube/v3", Yukle = "https://www.googleapis.com/upload/youtube/v3/videos",
            Jeton = "https://oauth2.googleapis.com/token", Onay = "https://accounts.google.com/o/oauth2/v2/auth";
        const string Yetki = "https://www.googleapis.com/auth/youtube";
        public static int Parca = 8 * 1024 * 1024;   // 256 KB'nin katı olmalı
        static string erisim; static DateTime erisimSon;

        // Google'dan indirilen client_secret JSON'undan kimlik ve gizli anahtar
        public static void DosyaOku(string json, out string kimlik, out string gizli)
        {
            var v = Json.Nesne(json);
            var k = Json.Al(v, "installed") ?? Json.Al(v, "web");
            kimlik = Json.Yazi(k, "client_id"); gizli = Json.Yazi(k, "client_secret");
            if (kimlik == null || gizli == null) throw new Exception("Bu dosya Google'ın client_secret JSON dosyası değil.");
            if (Json.Al(v, "installed") == null) throw new Exception("Bu JSON \"Web uygulaması\" için alınmış. Google'da \"Masaüstü uygulaması\" türünde yeni bir kimlik oluşturup onun JSON dosyasını seçin.");
        }

        static string B64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

        // Tarayıcıda Google onayı; cevap bu bilgisayardaki geçici bir porta döner
        public static string Baglan(string kimlik, string gizli, Func<bool> iptal)
        {
            var rnd = new byte[32];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(rnd);
            string dogrulayici = B64(rnd), durum = Guid.NewGuid().ToString("N");
            string sina;
            using (var h = SHA256.Create()) sina = B64(h.ComputeHash(Encoding.ASCII.GetBytes(dogrulayici)));
            var d = new TcpListener(IPAddress.Loopback, 0);
            d.Start();
            try
            {
                string don = "http://127.0.0.1:" + ((IPEndPoint)d.LocalEndpoint).Port + "/";
                string adres = Onay + "?" + Http.Form("client_id", kimlik, "redirect_uri", don, "response_type", "code", "scope", Yetki,
                    "access_type", "offline", "prompt", "consent", "state", durum, "code_challenge", sina, "code_challenge_method", "S256");
                Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true });
                var son = DateTime.UtcNow.AddMinutes(5);
                while (DateTime.UtcNow < son && !iptal())
                {
                    if (!d.Pending()) { Thread.Sleep(200); continue; }
                    using (var c = d.AcceptTcpClient())
                    {
                        c.ReceiveTimeout = 5000;
                        var s = c.GetStream();
                        var satir = new StreamReader(s).ReadLine() ?? "";
                        var q = Sorgu(satir);
                        string kod, st, hata;
                        q.TryGetValue("code", out kod); q.TryGetValue("state", out st); q.TryGetValue("error", out hata);
                        bool bizim = st == durum && (kod != null || hata != null);
                        var sayfa = "<html><meta charset=utf-8><body style='font-family:Segoe UI;text-align:center;margin-top:80px'><h2>" +
                            (bizim && kod != null ? "Bağlantı tamam. Bu sekmeyi kapatıp programa dönebilirsiniz." : "Bağlantı kurulamadı.") + "</h2></body></html>";
                        var govde = Encoding.UTF8.GetBytes(sayfa);
                        var bas = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + govde.Length + "\r\nConnection: close\r\n\r\n");
                        s.Write(bas, 0, bas.Length); s.Write(govde, 0, govde.Length);
                        if (!bizim) continue;
                        if (kod == null) throw new Exception("Google onayı verilmedi: " + hata);
                        var v = Http.Gonder("POST", Jeton, null, Http.FormTuru, Http.Form("client_id", kimlik, "client_secret", gizli, "code", kod,
                            "code_verifier", dogrulayici, "grant_type", "authorization_code", "redirect_uri", don)).Kontrol().Veri;
                        var yenileme = Json.Yazi(v, "refresh_token");
                        if (yenileme == null) throw new Exception("Google kalıcı izin vermedi. Tekrar deneyin.");
                        erisim = null;
                        return yenileme;
                    }
                }
                throw new Exception("Google onayı tamamlanmadı.");
            }
            finally { d.Stop(); }
        }

        static Dictionary<string, string> Sorgu(string satir)
        {
            var q = new Dictionary<string, string>();
            var p = satir.Split(' ');
            int i = p.Length > 1 ? p[1].IndexOf('?') : -1;
            if (i < 0) return q;
            foreach (var c in p[1].Substring(i + 1).Split('&'))
            {
                var kv = c.Split(new[] { '=' }, 2);
                if (kv.Length == 2) q[kv[0]] = Uri.UnescapeDataString(kv[1]);
            }
            return q;
        }

        public static void Unut() { erisim = null; }

        static Dictionary<string, string> Yetkili(Ayar a)
        {
            if (string.IsNullOrEmpty(a.YtYenileme)) throw new Exception("YouTube bağlı değil (YouTube bölümünden bağlanın).");
            lock (typeof(YouTube))
                if (erisim == null || DateTime.UtcNow > erisimSon)
                {
                    var c = Http.Gonder("POST", Jeton, null, Http.FormTuru, Http.Form("client_id", a.YtKimlik, "client_secret", Gizle.Ac(a.YtGizli), "refresh_token", Gizle.Ac(a.YtYenileme), "grant_type", "refresh_token"));
                    if (!c.Tamam) throw new Exception("YouTube izni geçersiz, yeniden bağlanın. " + c.Hata);
                    erisim = Json.Yazi(c.Veri, "access_token");
                    erisimSon = DateTime.UtcNow.AddMinutes(45);
                }
            return new Dictionary<string, string> { { "Authorization", "Bearer " + erisim } };
        }

        public static string KanalAdi(Ayar a)
        {
            var v = Http.Gonder("GET", Api + "/channels?part=snippet&mine=true", Yetkili(a)).Kontrol().Veri;
            var k = Json.Dizi(v, "items").FirstOrDefault();
            if (k == null) throw new Exception("Bu Google hesabında YouTube kanalı yok.");
            return Json.Yazi(k, "snippet.title");
        }

        public static List<string[]> Listeler(Ayar a)
        {
            var l = new List<string[]>(); string sayfa = null;
            do
            {
                var v = Http.Gonder("GET", Api + "/playlists?part=snippet&mine=true&maxResults=50" + (sayfa == null ? "" : "&pageToken=" + sayfa), Yetkili(a)).Kontrol().Veri;
                foreach (var o in Json.Dizi(v, "items")) l.Add(new[] { Json.Yazi(o, "id"), Json.Yazi(o, "snippet.title") });
                sayfa = Json.Yazi(v, "nextPageToken");
            } while (sayfa != null);
            return l;
        }

        // zaman gelecekteyse gizli yüklenip o saatte herkese açılır, değilse hemen herkese açık
        public static string Gonder(Ayar a, string dosya, string baslik, string aciklama, DateTime zaman, Action<int> yuzde, Func<bool> iptal)
        {
            long boy = new FileInfo(dosya).Length;
            var durum = new Dictionary<string, object> { { "selfDeclaredMadeForKids", a.YtCocuk } };
            if (zaman > DateTime.Now.AddMinutes(1)) { durum["privacyStatus"] = "private"; durum["publishAt"] = zaman.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture); }
            else durum["privacyStatus"] = "public";
            var govde = Json.Yaz(new { snippet = new { title = baslik, description = aciklama, categoryId = "22" }, status = durum });
            var b = Yetkili(a);
            b["X-Upload-Content-Length"] = boy.ToString();
            b["X-Upload-Content-Type"] = "video/*";
            var c = Http.Gonder("POST", Yukle + "?uploadType=resumable&part=snippet,status", b, "application/json; charset=UTF-8", govde).Kontrol();
            var oturum = c.Basliklar["Location"];
            if (oturum == null) throw new Exception("YouTube yükleme adresi vermedi.");

            long konum = 0; int deneme = 0;
            while (true)
            {
                if (iptal()) throw new Exception("Yükleme durduruldu.");
                Cevap r;
                try
                {
                    long n = Math.Min(Parca, boy - konum);
                    var h = Yetkili(a);
                    h["Content-Range"] = "bytes " + konum + "-" + (konum + n - 1) + "/" + boy;
                    r = Http.Gonder("PUT", oturum, h, "video/*", null, dosya, konum, n, x => yuzde((int)(x * 100 / boy)));
                    if (r.Kod >= 500) throw new IOException(r.Hata);
                }
                catch (IOException)
                {
                    // Bağlantı koptu: YouTube'a nerede kaldığını sorup oradan devam et
                    if (++deneme > 8) throw;
                    Thread.Sleep(Math.Min(60000, 2000 * deneme * deneme));
                    var h = Yetkili(a);
                    h["Content-Range"] = "bytes */" + boy;
                    try { r = Http.Gonder("PUT", oturum, h); } catch (IOException) { continue; }
                    if (r.Kod >= 500) continue;
                }
                if (r.Kod == 200 || r.Kod == 201) return Json.Yazi(r.Veri, "id");
                if (r.Kod != 308) r.Kontrol();
                var aralik = r.Basliklar["Range"];
                long yeni = aralik == null ? 0 : long.Parse(aralik.Substring(aralik.LastIndexOf('-') + 1)) + 1;
                if (yeni > konum) deneme = 0; else if (++deneme > 8) throw new Exception("Yükleme ilerlemiyor.");
                konum = yeni;
            }
        }

        // Kanaldaki videolar (planlanmış ve gizli olanlar dahil): başlık ve yüklenen dosya adı
        public static List<PlatformVideo> Videolarim(Ayar a)
        {
            var v = Http.Gonder("GET", Api + "/channels?part=contentDetails&mine=true", Yetkili(a)).Kontrol().Veri;
            var k = Json.Dizi(v, "items").FirstOrDefault();
            var liste = Json.Yazi(k, "contentDetails.relatedPlaylists.uploads");
            var l = new List<PlatformVideo>(); string sayfa = null;
            if (liste == null) return l;
            do
            {
                v = Http.Gonder("GET", Api + "/playlistItems?part=contentDetails&maxResults=50&playlistId=" + liste + (sayfa == null ? "" : "&pageToken=" + sayfa), Yetkili(a)).Kontrol().Veri;
                var kimlikler = Json.Dizi(v, "items").Select(o => Json.Yazi(o, "contentDetails.videoId")).Where(x => x != null).ToArray();
                sayfa = Json.Yazi(v, "nextPageToken");
                if (kimlikler.Length == 0) continue;
                var d = Http.Gonder("GET", Api + "/videos?part=snippet,fileDetails&id=" + string.Join(",", kimlikler), Yetkili(a)).Kontrol().Veri;
                foreach (var o in Json.Dizi(d, "items"))
                    l.Add(new PlatformVideo { Id = Json.Yazi(o, "id"), Baslik = Json.Yazi(o, "snippet.title") ?? "", Dosya = Json.Yazi(o, "fileDetails.fileName") ?? "" });
            } while (sayfa != null);
            return l;
        }

        // YouTube'daki yayın tarihleri: planlanmışsa planlanan, yayındaysa yayınlandığı saat
        public static Dictionary<string, DateTime> Tarihler(Ayar a, List<string> kimlikler)
        {
            var l = new Dictionary<string, DateTime>();
            for (int i = 0; i < kimlikler.Count; i += 50)
            {
                var v = Http.Gonder("GET", Api + "/videos?part=status,snippet&id=" + string.Join(",", kimlikler.Skip(i).Take(50)), Yetkili(a)).Kontrol().Veri;
                foreach (var o in Json.Dizi(v, "items"))
                {
                    var gizlilik = Json.Yazi(o, "status.privacyStatus");
                    var t = PlatformTarihi.Oku(gizlilik == "private" ? Json.Yazi(o, "status.publishAt") : gizlilik == "public" ? Json.Yazi(o, "snippet.publishedAt") : null);
                    var id = Json.Yazi(o, "id");
                    if (t != null && id != null) l[id] = t.Value;
                }
            }
            return l;
        }

        // Yüklenmiş, henüz yayınlanmamış videonun planlanan tarihi
        public static void TarihGuncelle(Ayar a, string id, DateTime zaman)
        {
            var v = Http.Gonder("GET", Api + "/videos?part=status&id=" + Uri.EscapeDataString(id), Yetkili(a)).Kontrol().Veri;
            var o = Json.Dizi(v, "items").FirstOrDefault();
            if (o == null) throw new Exception("Video YouTube'da bulunamadı.");
            if (Json.Yazi(o, "status.privacyStatus") != "private") throw new Exception("Video zaten yayında (ya da liste dışı); tarihi değiştirilemez.");
            var durum = new Dictionary<string, object> { { "privacyStatus", "private" }, { "publishAt", zaman.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture) } };
            // Gönderilmeyen alanlar sıfırlanır; mevcut değerler korunur
            foreach (var alan in new[] { "license", "embeddable", "publicStatsViewable", "selfDeclaredMadeForKids" })
            {
                var x = Json.Al(o, "status." + alan);
                if (x != null) durum[alan] = x;
            }
            Http.Gonder("PUT", Api + "/videos?part=status", Yetkili(a), "application/json; charset=UTF-8", Json.Yaz(new Dictionary<string, object> { { "id", id }, { "status", durum } })).Kontrol();
        }

        public static void ListeyeEkle(Ayar a, string liste, string video)
        {
            var g = Json.Yaz(new { snippet = new { playlistId = liste, resourceId = new { kind = "youtube#video", videoId = video } } });
            Http.Gonder("POST", Api + "/playlistItems?part=snippet", Yetkili(a), "application/json; charset=UTF-8", g).Kontrol();
        }
    }

    // ================= Facebook ve Instagram (Meta) =================
    public static class Meta
    {
        public static string Api = "https://graph.facebook.com/v25.0", Rupload = "https://rupload.facebook.com/ig-api-upload/";
        public static int Bekleme = 5000;

        static Dictionary<string, string> Oauth(string jeton) { return new Dictionary<string, string> { { "Authorization", "OAuth " + jeton } }; }

        // Kısa süreli jetonu ~60 günlüğe çevirir ve yönetilen Sayfaları (bağlı Instagram hesabıyla) getirir
        public static List<MetaSayfa> Baglan(string appId, string gizli, string jeton, out string uzunJeton)
        {
            var v = Http.Gonder("GET", Api + "/oauth/access_token?" + Http.Form("grant_type", "fb_exchange_token", "client_id", appId, "client_secret", gizli, "fb_exchange_token", jeton)).Kontrol().Veri;
            uzunJeton = Json.Yazi(v, "access_token");
            var l = new List<MetaSayfa>();
            string adres = Api + "/me/accounts?" + Http.Form("fields", "id,name,access_token,instagram_business_account{id,username}", "limit", "100", "access_token", uzunJeton);
            while (adres != null)
            {
                v = Http.Gonder("GET", adres).Kontrol().Veri;
                foreach (var o in Json.Dizi(v, "data"))
                    l.Add(new MetaSayfa { Id = Json.Yazi(o, "id"), Ad = Json.Yazi(o, "name"), Jeton = Json.Yazi(o, "access_token"), IgId = Json.Yazi(o, "instagram_business_account.id"), IgAd = Json.Yazi(o, "instagram_business_account.username") });
                adres = Json.Yazi(v, "paging.next");
            }
            if (l.Count == 0) throw new Exception("Bu jetonla yönettiğiniz bir Facebook Sayfası bulunamadı. İzin verirken Sayfanızı seçtiğinizden emin olun.");
            return l;
        }

        static List<PlatformVideo> Sayfalarda(string adres, string baslikAlani, string yaziAlani)
        {
            var l = new List<PlatformVideo>();
            for (int n = 0; adres != null && n < 50; n++)
            {
                var v = Http.Gonder("GET", adres).Kontrol().Veri;
                foreach (var o in Json.Dizi(v, "data"))
                    l.Add(new PlatformVideo { Id = Json.Yazi(o, "id"), Baslik = Json.Yazi(o, baslikAlani) ?? "", Yazi = Json.Yazi(o, yaziAlani) ?? "" });
                adres = Json.Yazi(v, "paging.next");
            }
            return l;
        }
        public static List<PlatformVideo> FacebookVideolari(string sayfaId, string sayfaJeton)
        {
            return Sayfalarda(Api + "/" + sayfaId + "/videos?" + Http.Form("fields", "id,title,description", "limit", "100", "access_token", Gizle.Ac(sayfaJeton)), "title", "description");
        }
        public static List<PlatformVideo> InstagramVideolari(string igId, string sayfaJeton)
        {
            return Sayfalarda(Api + "/" + igId + "/media?" + Http.Form("fields", "id,caption", "limit", "100", "access_token", Gizle.Ac(sayfaJeton)), "title", "caption");
        }

        // Planlanmış, henüz yayınlanmamış videonun Facebook'taki tarihi
        public static DateTime? Tarih(string videoId, string sayfaJeton)
        {
            var v = Http.Gonder("GET", Api + "/" + videoId + "?" + Http.Form("fields", "published,scheduled_publish_time", "access_token", Gizle.Ac(sayfaJeton))).Kontrol().Veri;
            if (string.Equals(Json.Yazi(v, "published"), "true", StringComparison.OrdinalIgnoreCase)) return null;
            return PlatformTarihi.Oku(Json.Yazi(v, "scheduled_publish_time"));
        }

        // Sayfanın henüz yayınlanmamış, planlanmış gönderileri
        public static List<PlatformVideo> PlanliVideolar(string sayfaId, string sayfaJeton)
        {
            var l = new List<PlatformVideo>();
            string adres = Api + "/" + sayfaId + "/scheduled_posts?" + Http.Form("fields", "message,scheduled_publish_time,attachments{title,target{id}}", "limit", "100", "access_token", Gizle.Ac(sayfaJeton));
            for (int n = 0; adres != null && n < 50; n++)
            {
                var v = Http.Gonder("GET", adres).Kontrol().Veri;
                foreach (var o in Json.Dizi(v, "data"))
                    foreach (var ek in Json.Dizi(o, "attachments.data"))
                    {
                        var id = Json.Yazi(ek, "target.id");
                        if (!string.IsNullOrEmpty(id))
                            l.Add(new PlatformVideo { Id = id, Baslik = Json.Yazi(ek, "title") ?? "", Yazi = Json.Yazi(o, "message") ?? "", Tarih = PlatformTarihi.Oku(Json.Yazi(o, "scheduled_publish_time")) });
                    }
                adres = Json.Yazi(v, "paging.next");
            }
            return l;
        }

        // Kayıtlı numarası artık bulunamayan videoyu Sayfada başlığından arar: önce planlananlarda, sonra videolarda
        public static PlatformVideo YeniKayit(Video video, string sayfaId, string sayfaJeton, string eskiId)
        {
            try
            {
                List<PlatformVideo> l = null;
                try { l = PlanliVideolar(sayfaId, sayfaJeton).Where(x => x.Id != eskiId).ToList(); }
                catch { }
                var b = l == null ? null : Yuklu.Bul(video, 1, l);
                if (b != null) return b;
                b = Yuklu.Bul(video, 1, FacebookVideolari(sayfaId, sayfaJeton).Where(x => x.Id != eskiId).ToList());
                if (b != null) b.Tarih = Tarih(b.Id, sayfaJeton);
                return b;
            }
            catch { return null; }
        }

        public static bool Bulunamadi(string h) { return (h ?? "").Contains("does not exist"); }

        public static DateTime? InstagramTarih(string id, string sayfaJeton)
        {
            var v = Http.Gonder("GET", Api + "/" + id + "?" + Http.Form("fields", "timestamp", "access_token", Gizle.Ac(sayfaJeton))).Kontrol().Veri;
            return PlatformTarihi.Oku(Json.Yazi(v, "timestamp"));
        }

        public static bool PlanHatasi(string h)
        {
            h = (h ?? "").ToLowerInvariant();
            return h.Contains("schedul") || h.Contains("publish time") || h.Contains("publish_time") || h.Contains("planla");
        }

        public static void TarihGuncelle(string videoId, string sayfaJeton, DateTime zaman)
        {
            string jeton = Gizle.Ac(sayfaJeton);
            var v = Http.Gonder("GET", Api + "/" + videoId + "?" + Http.Form("fields", "published", "access_token", jeton)).Kontrol().Veri;
            if (string.Equals(Json.Yazi(v, "published"), "true", StringComparison.OrdinalIgnoreCase)) throw new Exception("Video zaten yayında; tarihi değiştirilemez.");
            long unix = (long)(zaman.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            Http.Gonder("POST", Api + "/" + videoId, null, Http.FormTuru,
                Http.Form("published", "false", "scheduled_publish_time", unix.ToString(System.Globalization.CultureInfo.InvariantCulture), "access_token", jeton)).Kontrol();
        }

        public static string FacebookGonder(Ayar a, string sayfaId, string sayfaJeton, string dosya, string baslik, string aciklama, DateTime? planla, Action<int> yuzde)
        {
            if (string.IsNullOrEmpty(sayfaId)) throw new Exception("Facebook bağlı değil (Facebook bölümünden bağlanın).");
            long boy = new FileInfo(dosya).Length;
            // Bütün adımlar Sayfa anahtarıyla: bu anahtarın bitiş tarihi yok
            string jeton = Gizle.Ac(sayfaJeton), adres = Api + "/" + sayfaId + "/videos";
            var v = Http.Gonder("POST", adres, null, Http.FormTuru, Http.Form("upload_phase", "start", "file_size", boy.ToString(), "access_token", jeton)).Kontrol().Veri;
            string oturum = Json.Yazi(v, "upload_session_id"), id = Json.Yazi(v, "video_id");
            long bas = long.Parse(Json.Yazi(v, "start_offset")), son = long.Parse(Json.Yazi(v, "end_offset"));
            // Facebook hangi parçayı isterse onu gönderir
            for (int deneme = 0; bas < son; )
            {
                try
                {
                    var c = ParcaGonder(adres, jeton, oturum, dosya, bas, (int)(son - bas));
                    if (c.Kod >= 500) throw new IOException(c.Hata);
                    var d = c.Kontrol().Veri;
                    long yeni = long.Parse(Json.Yazi(d, "start_offset"));
                    son = long.Parse(Json.Yazi(d, "end_offset"));
                    if (yeni > bas) deneme = 0; else if (++deneme > 5) throw new Exception("Yükleme ilerlemiyor.");
                    bas = yeni;
                    yuzde((int)(bas * 99 / boy));
                }
                catch (IOException)
                {
                    if (++deneme > 5) throw;
                    Thread.Sleep(Bekleme * deneme);
                }
            }
            Http.Kesildiyse();
            var form = Http.Form("upload_phase", "finish", "upload_session_id", oturum, "access_token", jeton, "title", baslik, "description", aciklama,
                "published", planla == null ? null : "false",
                "scheduled_publish_time", planla == null ? null : ((long)(planla.Value.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).ToString());
            Cevap y;
            try { y = Http.Gonder("POST", adres, null, Http.FormTuru, form); }
            catch (IOException ex) { throw new BelirsizHata("Facebook'un cevabı alınamadı. Video Sayfada oluşmuş olabilir; kontrol edin. " + ex.Message); }
            if (!y.Tamam && y.Kod < 500 && planla != null && planla.Value - DateTime.Now > Gonderici.FbKisa && PlanHatasi(y.Hata)) throw new PlanRed(y.Hata);
            y.Kontrol();
            yuzde(100);
            return id;
        }

        static Cevap ParcaGonder(string adres, string jeton, string oturum, string dosya, long bas, int uzunluk)
        {
            string sinir = "----Technoscope" + Guid.NewGuid().ToString("N");
            var ms = new MemoryStream();
            Action<string> yaz = t => { var b = Encoding.UTF8.GetBytes(t); ms.Write(b, 0, b.Length); };
            string[] alanlar = { "access_token", jeton, "upload_phase", "transfer", "upload_session_id", oturum, "start_offset", bas.ToString() };
            for (int i = 0; i < alanlar.Length; i += 2)
                yaz("--" + sinir + "\r\nContent-Disposition: form-data; name=\"" + alanlar[i] + "\"\r\n\r\n" + alanlar[i + 1] + "\r\n");
            yaz("--" + sinir + "\r\nContent-Disposition: form-data; name=\"video_file_chunk\"; filename=\"parca\"\r\nContent-Type: application/octet-stream\r\n\r\n");
            var veri = new byte[uzunluk];
            using (var f = File.OpenRead(dosya))
            {
                f.Position = bas;
                for (int okunan = 0, n; okunan < uzunluk; okunan += n)
                    if ((n = f.Read(veri, okunan, uzunluk - okunan)) <= 0) throw new Exception("Dosya okunamadı.");
            }
            ms.Write(veri, 0, veri.Length);
            yaz("\r\n--" + sinir + "--\r\n");
            return Http.Gonder("POST", adres, null, "multipart/form-data; boundary=" + sinir, ham: ms.ToArray());
        }

        public static string InstagramGonder(string igId, string sayfaJeton, string dosya, string yazi, Action<int> yuzde, Func<bool> iptal)
        {
            if (string.IsNullOrEmpty(igId)) throw new Exception("Instagram bağlı değil (Instagram bölümüne bakın).");
            long boy = new FileInfo(dosya).Length;
            string jeton = Gizle.Ac(sayfaJeton);
            var v = Http.Gonder("POST", Api + "/" + igId + "/media", null, Http.FormTuru,
                Http.Form("upload_type", "resumable", "media_type", "REELS", "caption", yazi, "access_token", jeton)).Kontrol().Veri;
            var kap = Json.Yazi(v, "id");
            var b = Oauth(jeton); b["offset"] = "0"; b["file_size"] = boy.ToString();
            Http.Gonder("POST", Rupload + kap, b, "application/octet-stream", null, dosya, 0, boy, x => yuzde((int)(x * 95 / boy))).Kontrol();
            // Instagram videoyu işleyene kadar bekle (en çok 30 dakika)
            var son = DateTime.UtcNow.AddMinutes(30);
            while (true)
            {
                if (iptal()) throw new Exception("Yükleme durduruldu.");
                var d = Http.Gonder("GET", Api + "/" + kap + "?fields=status_code,status", Oauth(jeton)).Kontrol().Veri;
                var kod = Json.Yazi(d, "status_code");
                if (kod == "FINISHED") break;
                if (kod == "ERROR" || kod == "EXPIRED") throw new Exception("Instagram videoyu kabul etmedi: " + Json.Yazi(d, "status"));
                if (DateTime.UtcNow > son) throw new Exception("Instagram videoyu 30 dakikada işleyemedi.");
                Thread.Sleep(Bekleme);
            }
            Http.Kesildiyse();
            Cevap y;
            try { y = Http.Gonder("POST", Api + "/" + igId + "/media_publish", null, Http.FormTuru, Http.Form("creation_id", kap, "access_token", jeton)); }
            catch (IOException ex) { throw new BelirsizHata("Instagram'ın cevabı alınamadı. Video yayınlanmış olabilir; kontrol edin. " + ex.Message); }
            var id = Json.Yazi(y.Kontrol().Veri, "id");
            yuzde(100);
            return id;
        }
    }

    public static class PlatformTarihi
    {
        // "2027-01-05T17:00:00Z", "...+0000" ya da Unix saniyesi → bu bilgisayarın saati
        public static DateTime? Oku(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            long unix;
            if (long.TryParse(s, out unix)) return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(unix).ToLocalTime();
            DateTimeOffset t;
            return DateTimeOffset.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t) ? t.LocalDateTime : (DateTime?)null;
        }
    }

    public class PlatformVideo { public string Id, Baslik = "", Yazi = "", Dosya = ""; public DateTime? Tarih; }
    public class PlanRed : Exception { public PlanRed(string m) : base(m) { } }
    public class BelirsizHata : Exception { public BelirsizHata(string m) : base(m) { } }
    public class MetaSayfa { public string Id, Ad, Jeton, IgId, IgAd; public override string ToString() { return Ad; } }
}
