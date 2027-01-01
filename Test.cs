// Technoscope Uploader — kendi kendine test:  --selftest sonuc.txt
// Google ve Meta yerine bu bilgisayardaki sahte bir sunucu kullanılır; gerçek hesaplara hiçbir şey gönderilmez.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Technoscope
{
    class Sahte
    {
        public readonly string Adres; readonly HttpListener l = new HttpListener();
        public readonly List<string> Istekler = new List<string>(); public long Alinan; public bool BirKezBoz;

        public Sahte()
        {
            var t = new TcpListener(IPAddress.Loopback, 0); t.Start(); int port = ((IPEndPoint)t.LocalEndpoint).Port; t.Stop();
            Adres = "http://localhost:" + port;
            l.Prefixes.Add(Adres + "/"); l.Start();
            new Thread(() => { while (l.IsListening) { try { Cevapla(l.GetContext()); } catch { } } }) { IsBackground = true }.Start();
        }

        void Cevapla(HttpListenerContext c)
        {
            var q = c.Request; var y = c.Response;
            var ms = new MemoryStream(); q.InputStream.CopyTo(ms);
            string yol = q.Url.AbsolutePath, govde = ms.Length < 100000 ? Encoding.UTF8.GetString(ms.ToArray()) : "";
            lock (Istekler) Istekler.Add(q.HttpMethod + " " + q.Url.PathAndQuery + " " + govde);
            string j = "{}";
            if (yol == "/token") j = "{\"access_token\":\"erisim\"}";
            else if (yol == "/yukle") { y.Headers["Location"] = Adres + "/oturum"; }
            else if (yol == "/oturum")
            {
                var r = q.Headers["Content-Range"];
                if (BirKezBoz && r.StartsWith("bytes 262144-")) { BirKezBoz = false; y.StatusCode = 503; }
                else
                {
                    long toplam = long.Parse(r.Substring(r.IndexOf('/') + 1));
                    if (!r.Contains("*")) Alinan = long.Parse(r.Split('-')[0].Substring(6)) + ms.Length;
                    if (Alinan >= toplam) j = "{\"id\":\"yt123\"}";
                    else { y.StatusCode = 308; if (Alinan > 0) y.Headers["Range"] = "bytes=0-" + (Alinan - 1); }
                }
            }
            else if (yol.EndsWith("/playlistItems")) j = "{\"id\":\"x\"}";
            else if (yol.EndsWith("/yt/videos")) j = "{\"items\":[{\"id\":\"yt9\",\"status\":{\"privacyStatus\":\"private\",\"embeddable\":true,\"publishAt\":\"2027-03-01T12:00:00Z\"}}]}";
            else if (yol.EndsWith("/fb9")) j = "{\"published\":false,\"success\":true,\"scheduled_publish_time\":\"2027-03-02T12:00:00+0000\"}";
            else if (yol.EndsWith("/playlists")) j = "{\"items\":[{\"id\":\"PL1\",\"snippet\":{\"title\":\"Dersler\"}}]}";
            else if (yol.EndsWith("/oauth/access_token")) j = "{\"access_token\":\"uzun\"}";
            else if (yol.EndsWith("/88/scheduled_posts")) j = "{\"data\":[{\"message\":\"m\",\"scheduled_publish_time\":1803902400,\"attachments\":{\"data\":[{\"title\":\"Yeni Kayıt\",\"target\":{\"id\":\"fbyeni\"}}]}}]}";
            else if (yol.EndsWith("/me/accounts")) j = "{\"data\":[{\"id\":\"55\",\"name\":\"Sayfa\",\"access_token\":\"sj\",\"instagram_business_account\":{\"id\":\"77\",\"username\":\"ig\"}}]}";
            else if (yol.EndsWith("/55/videos") || yol.EndsWith("/56/videos"))
            {
                if (govde.Contains("upload_phase=start")) { Alinan = 0; j = "{\"upload_session_id\":\"o1\",\"video_id\":\"fb1\",\"start_offset\":\"0\",\"end_offset\":\"300000\"}"; }
                else if (govde.Contains("upload_phase=finish")) j = "{\"success\":true}";
                else
                {
                    var m = Encoding.GetEncoding(28591).GetString(ms.ToArray());
                    int i = m.IndexOf("application/octet-stream\r\n\r\n") + 28, son = m.LastIndexOf("\r\n------Technoscope");
                    Alinan += son - i;
                    long boy = 700000, uc = Math.Min(boy, Alinan + 300000);
                    j = "{\"start_offset\":\"" + Alinan + "\",\"end_offset\":\"" + uc + "\"}";
                }
            }
            else if (yol.EndsWith("/77/media")) j = "{\"id\":\"kap1\"}";
            else if (yol.StartsWith("/rupload/")) { Alinan = ms.Length; j = "{\"success\":true}"; }
            else if (yol.EndsWith("/kap1")) j = "{\"status_code\":\"FINISHED\"}";
            else if (yol.EndsWith("/media_publish")) j = "{\"id\":\"ig1\"}";
            else { y.StatusCode = 404; j = "{\"error\":{\"message\":\"yok\"}}"; }
            var b = Encoding.UTF8.GetBytes(j);
            y.ContentLength64 = b.Length; y.OutputStream.Write(b, 0, b.Length); y.Close();
        }

        public string Bul(string bas) { lock (Istekler) return Istekler.FirstOrDefault(s => s.StartsWith(bas)) ?? ""; }
    }

    static class Test
    {
        static readonly StringBuilder rapor = new StringBuilder();
        static int hata;
        static void Kontrol(bool ok, string ad) { rapor.AppendLine((ok ? "OK    " : "HATA  ") + ad); if (!ok) hata++; }

        public static int Calistir(string cikti)
        {
            var k = Path.Combine(Path.GetTempPath(), "uploader-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(k);
            try { Testler(k); }
            catch (Exception ex) { Kontrol(false, ex.ToString()); }
            try { Directory.Delete(k, true); } catch { }
            rapor.AppendLine(hata == 0 ? "TÜMÜ GEÇTİ" : hata + " HATA");
            File.WriteAllText(cikti, rapor.ToString(), Encoding.UTF8);
            return hata == 0 ? 0 : 1;
        }

        static void Testler(string k)
        {
            var s = new Sahte();
            YouTube.Api = s.Adres + "/yt"; YouTube.Yukle = s.Adres + "/yukle"; YouTube.Jeton = s.Adres + "/token"; YouTube.Parca = 262144;
            Meta.Api = s.Adres + "/g"; Meta.Rupload = s.Adres + "/rupload/"; Meta.Bekleme = 10;

            var dosya = Path.Combine(k, "Bölüm 1.mp4");
            var icerik = new byte[700000]; new Random(1).NextBytes(icerik); File.WriteAllBytes(dosya, icerik);

            // Depo, parmak izi, gizli anahtar
            var d = new Depo(Path.Combine(k, "depo"));
            var a = d.Ayar;
            a.YtKimlik = "id"; a.YtGizli = Gizle.Sakla("gizli"); a.YtYenileme = Gizle.Sakla("yenile");
            Kontrol(Gizle.Ac(a.YtGizli) == "gizli" && a.YtGizli != "gizli", "Gizli anahtar şifreli saklanıyor");
            var zaman = DateTime.Today.AddDays(3).AddHours(18).AddMinutes(30);
            var v = new Video { Dosya = dosya, Baslik = "Başlık ğüş", Aciklama = "Satır 1\nSatır 2", Zaman = zaman, Yt = true, Fb = true, Ig = true, Parmak = Depo.ParmakIzi(dosya), ListeId = "PL1" };
            d.Videolar.Add(v); d.Kaydet(); d.Kaydet();
            var d2 = new Depo(Path.Combine(k, "depo"));
            Kontrol(d2.Videolar.Count == 1 && d2.Videolar[0].Zaman == zaman && d2.Videolar[0].Baslik == v.Baslik, "Liste kaydedilip geri okunuyor (saat kaymıyor)");
            var kopya = Path.Combine(k, "baska ad.mp4"); File.Copy(dosya, kopya);
            Kontrol(Depo.ParmakIzi(kopya) == v.Parmak, "Adı değişen aynı video tanınıyor");

            // Meta bağlantısı
            string uzun;
            var sayfalar = Meta.Baglan("999", "g", "kisa", out uzun);
            Kontrol(uzun == "uzun" && sayfalar.Count == 1 && sayfalar[0].IgId == "77", "Facebook Sayfası ve Instagram hesabı bulunuyor");
            a.FbAppId = "999"; a.FbJeton = Gizle.Sakla(uzun); a.FbSayfaId = "55"; a.FbSayfaJeton = Gizle.Sakla("sj"); a.IgId = "77";
            Kontrol(YouTube.Listeler(a).Single()[1] == "Dersler", "Oynatma listeleri okunuyor");

            // Sıra kuralları
            var simdi = DateTime.Now;
            var w = new Video { Zaman = simdi.AddDays(200) };
            Kontrol(Gonderici.Hazir(w, 0, simdi) && !Gonderici.Hazir(w, 1, simdi) && !Gonderici.Hazir(w, 2, simdi), "200 gün sonrası: yalnız YouTube hemen yüklenir");
            w.Zaman = simdi.AddDays(100);
            Kontrol(Gonderici.Hazir(w, 1, simdi) && !Gonderici.Hazir(w, 1, simdi, true), "Facebook 6 aya kadar hemen; reddedilirse 29 gün");
            w.Zaman = simdi.AddDays(3);
            Kontrol(Gonderici.Hazir(w, 1, simdi) && !Gonderici.Hazir(w, 2, simdi), "3 gün sonrası: Facebook hemen planlanır, Instagram bekler");
            w.Zaman = simdi.AddMinutes(-1);
            Kontrol(Gonderici.Hazir(w, 2, simdi) && !Gonderici.Kacti(w, 2, simdi), "Saati gelen gönderilir");
            w.Zaman = simdi.AddHours(-2);
            Kontrol(Gonderici.Kacti(w, 2, simdi), "Saati kaçan sorulmadan gönderilmez");

            // Gönderim
            var g = new Gonderici(d);
            v.Isler[0].Durum = v.Isler[1].Durum = v.Isler[2].Durum = Durum.Sirada;
            s.BirKezBoz = true;
            Kontrol(g.Tur() && v.Isler[0].Durum == Durum.Tamam && v.Isler[0].VideoId == "yt123" && s.Alinan == icerik.Length, "YouTube parça parça yüklüyor, hatadan sonra devam ediyor " + v.Isler[0].Not);
            var bas = s.Bul("POST /yukle");
            Kontrol(bas.Contains("\"publishAt\":\"" + zaman.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture)) && bas.Contains("\"private\""), "YouTube'da yayın saati doğru planlanıyor");
            Kontrol(s.Bul("POST /yt/playlistItems").Contains("PL1"), "Oynatma listesine ekleniyor");
            s.Alinan = 0;
            Kontrol(g.Tur() && v.Isler[1].Durum == Durum.Tamam && s.Alinan == icerik.Length, "Facebook yüklemesi " + v.Isler[1].Not);
            string fb; lock (s.Istekler) fb = s.Istekler.First(x => x.Contains("upload_phase=finish"));
            Kontrol(fb.Contains("published=false") && fb.Contains("scheduled_publish_time=") && fb.Contains("access_token=sj") && v.Isler[1].VideoId == "fb1", "Facebook'ta planlanıyor");
            Kontrol(!g.Tur() && v.Isler[2].Durum == Durum.Sirada, "Instagram saatini bekliyor");
            v.Zaman = DateTime.Now.AddSeconds(-5); s.Alinan = 0;
            Kontrol(g.Tur() && v.Isler[2].Durum == Durum.Tamam && s.Alinan == icerik.Length && s.Bul("POST /g/77/media_publish").Contains("kap1"), "Instagram saati gelince yayınlıyor " + v.Isler[2].Not);
            Kontrol(d.Yuklenmis(v, 0) != null && d.Yuklenmis(v, 1) != null && d.Yuklenmis(new Video { Parmak = v.Parmak }, 2) != null, "Yüklenen video hatırlanıyor (ikinci kez sorulur)");
            var eski = new Video { Dosya = dosya, Zaman = DateTime.Now.AddDays(-1), Yt = true };
            eski.Isler[0].Durum = Durum.Sirada; d.Videolar.Add(eski);
            Kontrol(!g.Tur() && eski.Isler[0].Durum == Durum.Kacti, "Saati geçen video bekletiliyor");

            // İkinci Facebook Sayfası: kendi anahtarı ve geçmişi
            a.Sayfalar["56"] = new SayfaBilgi { Ad = "İkinci", Jeton = Gizle.Sakla("sj2") };
            var iki = new Video { Dosya = dosya, Zaman = DateTime.Now.AddDays(2), Fb = true, Parmak = v.Parmak };
            Kontrol(d.Yuklenmis(iki, 1) != null && !d.Gecmis.Any(x => x.Platform == Depo.Anahtar(1, "56")), "2. Sayfanın geçmişi ayrı tutuluyor");
            iki.Isler[1] = new Is { Durum = Durum.Sirada, Sayfa = "56" }; d.Videolar.Add(iki);
            Kontrol(g.Tur() && iki.Isler[1].Durum == Durum.Tamam && s.Bul("POST /g/56/videos").Contains("access_token=sj2") && d.Gecmis.Any(x => x.Platform == Depo.Anahtar(1, "56")), "2. Sayfaya kendi anahtarıyla yükleniyor " + iki.Isler[1].Not);
            var eskiListe = Path.Combine(k, "eski"); Directory.CreateDirectory(eskiListe);
            File.WriteAllText(Path.Combine(eskiListe, "liste.json"), "[{\"Dosya\":\"a.mp4\",\"Isler\":[{},{},{}]}]");
            Kontrol(new Depo(eskiListe).Videolar.Single().Isler.Length == 3, "v2.0 listesi okunuyor");

            // Yüklemeyi durdur
            var dur1 = new Video { Dosya = dosya, Zaman = DateTime.Now.AddDays(1), Fb = true, Parmak = "k" };
            var dur2 = new Video { Dosya = dosya, Zaman = DateTime.Now.AddDays(2), Fb = true, Parmak = "l" };
            dur1.Isler[1] = new Is { Durum = Durum.Sirada }; dur2.Isler[1] = new Is { Durum = Durum.Sirada };
            d.Videolar.Add(dur1); d.Videolar.Add(dur2);
            int bitirme; lock (s.Istekler) bitirme = s.Istekler.Count(x => x.Contains("upload_phase=finish"));
            var once = g.Degisti; g.Degisti = () => { if (dur1.Isler[1].Durum == Durum.Yukleniyor && dur1.Isler[1].Yuzde > 0) { g.Degisti = once; g.Durdur(); } };
            g.Tur(); g.Degisti = once;
            lock (s.Istekler) bitirme = s.Istekler.Count(x => x.Contains("upload_phase=finish")) - bitirme;
            Kontrol(bitirme == 0 && dur1.Isler[1].Durum == Durum.Yok && dur2.Isler[1].Durum == Durum.Yok && dur1.Fb && !g.Tur(), "Yüklemeyi durdur: süren kesiliyor, sıradaki iptal " + dur1.Isler[1].Durum);
            d.Videolar.Remove(dur1); d.Videolar.Remove(dur2);

            // Tarih güncelleme
            Meta.TarihGuncelle("fb9", Gizle.Sakla("sj"), new DateTime(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc));
            Kontrol(s.Bul("POST /g/fb9").Contains("scheduled_publish_time=1803902400"), "Facebook tarihi güncelleniyor");
            YouTube.TarihGuncelle(a, "yt9", new DateTime(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc));
            var put = s.Bul("PUT /yt/videos");
            Kontrol(put.Contains("2027-03-01T12:00:00Z") && put.Contains("private") && put.Contains("embeddable"), "YouTube tarihi güncelleniyor, diğer ayarlar korunuyor");

            // Platformdaki tarihi geri okuma
            var mart1 = new DateTime(2027, 3, 1, 12, 0, 0, DateTimeKind.Utc).ToLocalTime();
            DateTime okunan;
            Kontrol(YouTube.Tarihler(a, new List<string> { "yt9" }).TryGetValue("yt9", out okunan) && okunan == mart1, "YouTube'daki tarih okunuyor");
            Kontrol(Meta.Tarih("fb9", Gizle.Sakla("sj")) == mart1.AddDays(1) && PlatformTarihi.Oku("1803902400") == mart1, "Facebook'taki tarih okunuyor");
            Kontrol(Meta.Bulunamadi("(400) Unsupported get request. Object with ID '1' does not exist") && !Meta.Bulunamadi("(400) Invalid OAuth access token"), "Facebook'ta bulunamayan video ayırt ediliyor");
            var yk = Meta.YeniKayit(new Video { Baslik = "Yeni kayıt", Dosya = "a.mp4" }, "88", Gizle.Sakla("sj"), "eski");
            Kontrol(yk != null && yk.Id == "fbyeni" && yk.Tarih == mart1, "Bulunamayan video planlananlarda başlığından bulunuyor");
            Func<int, string> biten = saat => Gonderici.BittiYazisi(new Is { Durum = Durum.Tamam, Not = "Planlandı", Yayin = new DateTime(2027, 1, 12, saat, 0, 0) }, "Sayfa", "a.mp4");
            Kontrol(biten(19) == "✓ Yüklendi, 12.01.2027 19:00'da yayınlanacak. Sayfa: a.mp4" && biten(18).Contains("18:00'de"), "Yükleme bitince yayın tarihi yazıyor");
            d.Kaydet();
            Kontrol(new Depo(Path.Combine(k, "depo")).Videolar[0].Isler[0].Yayin == v.Isler[0].Yayin && v.Isler[0].Yayin != null, "Platform tarihi saklanıyor");

            // Sekmeler
            var st = Path.Combine(k, "sekme"); var ds = new Depo(st);
            Kontrol(string.Join(",", ds.Ayar.Sekmeler) == "Yükleme 1,Yükleme 2", "İlk açılışta Yükleme 1 ve 2");
            ds.Ayar.Sayfalar["55"] = new SayfaBilgi { Ad = "Deutsch", Jeton = "j1" }; ds.Ayar.Sayfalar["56"] = new SayfaBilgi { Ad = "Türkçe", Jeton = "j2" };
            ds.SayfaSekmeleriniKur(new List<string> { "55", "56" });
            Kontrol(string.Join(",", ds.Ayar.Sekmeler) == "Deutsch,Türkçe" && ds.Ayar.FbSayfaId == "55", "Bağlanınca her Sayfaya bir sekme " + string.Join(",", ds.Ayar.Sekmeler));
            ds.PresetAc("Türkçe");
            Kontrol(ds.Ayar.FbSayfaId == "56" && ds.Ayar.FbSayfaJeton == "j2", "Sekme kendi Sayfasını getiriyor");
            Kontrol(ds.SekmeAdi("Deutsch", "Almanca") && !ds.SekmeAdi("Almanca", "Türkçe") && ds.SekmeSayfasi("Almanca") == "55", "Sekme adı değişiyor, Sayfası kalıyor");
            ds.SayfaSekmeleriniKur(new List<string> { "55", "56" });
            Kontrol(ds.Ayar.Sekmeler.Count == 2, "Yeniden bağlanınca sekme çoğalmıyor");
            var ye = ds.SekmeEkle("55"); ds.Kaydet();
            var tekrar = new Depo(st);
            Kontrol(ye == "Yükleme 1" && tekrar.Ayar.Sekmeler.Count == 3 && tekrar.SekmeSayfasi(ye) == "55" && tekrar.Ayar.SayfaSekmeli, "+ ile sekme ve Sayfası saklanıyor");

            // v13 listesi: iki kutulu videolar Sayfalarının sekmelerine taşınır
            var es = Path.Combine(k, "v13"); Directory.CreateDirectory(es);
            File.WriteAllText(Path.Combine(es, "liste.json"), "[{\"Dosya\":\"a.mp4\",\"Preset\":\"Yükleme 1\",\"Fb\":true},{\"Dosya\":\"b.mp4\",\"Preset\":\"Yükleme 1\",\"Fb2\":true,\"Isler\":[{},{},{},{\"Durum\":3,\"Sayfa\":\"56\",\"VideoId\":\"t\"}]},{\"Dosya\":\"c.mp4\",\"Preset\":\"Yükleme 1\",\"Fb\":true,\"Fb2\":true,\"Isler\":[{},{\"Durum\":1,\"Sayfa\":\"55\"},{},{\"Durum\":1,\"Sayfa\":\"56\"}]}]");
            File.WriteAllText(Path.Combine(es, "ayar.json"), "{\"Preset\":\"Yükleme 1\",\"Sekmeler\":[\"Yükleme 1\",\"Yükleme 2\"],\"FbSayfaId\":\"55\",\"FbSayfaAd\":\"Deutsch\",\"FbSayfa2Id\":\"56\",\"FbSayfa2Ad\":\"Türkçe\"}");
            var d13 = new Depo(es);
            var de = d13.Videolar.Where(x => x.Preset == "Deutsch").ToList(); var trk = d13.Videolar.Where(x => x.Preset == "Türkçe").ToList();
            Kontrol(string.Join(",", d13.Ayar.Sekmeler) == "Deutsch,Türkçe" && d13.Ayar.Preset == "Deutsch" && string.Join(",", de.Select(x => x.Dosya)) == "a.mp4,c.mp4" && string.Join(",", trk.Select(x => x.Dosya)) == "b.mp4,c.mp4", "Eski liste Sayfa sekmelerine taşınıyor " + string.Join(",", d13.Ayar.Sekmeler) + " / " + string.Join(",", de.Select(x => x.Dosya)) + " / " + string.Join(",", trk.Select(x => x.Dosya)));
            Kontrol(d13.Videolar.All(x => x.Fb && !x.Fb2 && x.Isler.Length == 3) && de[1].Isler[1].Durum == Durum.Sirada && de[1].Isler[1].Sayfa == "55" && trk[1].Isler[1].Sayfa == "56" && trk[0].Isler[1].Durum == Durum.Tamam && trk[0].Isler[1].VideoId == "t", "Yükleme durumları korunuyor");

            // Platformda zaten olanlar
            var pl = new List<PlatformVideo> { new PlatformVideo { Id = "1", Baslik = "Ders – Teil 10" }, new PlatformVideo { Id = "2", Dosya = "Ders 1.mov" } };
            Kontrol(Yuklu.Bul(new Video { Dosya = "a.mov", Baslik = "Ders - Teil 1" }, 0, pl) == null && Yuklu.Bul(new Video { Dosya = "x/Ders 1.mov", Baslik = "z" }, 0, pl).Id == "2", "Yüklü kontrolü: Teil 1 ile Teil 10 karışmıyor, dosya adı tanınıyor");

            // Eksik bilgi
            var bos = new Video { Dosya = dosya, Baslik = "x" };
            var e = AnaForm.Eksikler(bos, a);
            Kontrol(e.Contains("platform seçilmedi") && e.Contains("yayın tarihi seçilmedi"), "Eksik bilgiyle gönderilmiyor");

            Belgeler(k);
        }

        static void Zip(string yol, params string[] adIcerik)
        {
            using (var z = new ZipArchive(File.Create(yol), ZipArchiveMode.Create))
                for (int i = 0; i + 1 < adIcerik.Length; i += 2)
                    using (var w = new StreamWriter(z.CreateEntry(adIcerik[i]).Open(), new UTF8Encoding(false))) w.Write(adIcerik[i + 1]);
        }

        static void Belgeler(string k)
        {
            var vs = new List<Video> { new Video { Dosya = Path.Combine(k, "Bölüm 1.mp4") }, new Video { Dosya = Path.Combine(k, "bolum_2.mp4") } };
            Func<string, string> p = t => "<w:p><w:r><w:t>" + t + "</w:t></w:r></w:p>";
            Func<string, string> docx = g => "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>" + g + "</w:body></w:document>";
            var yol = Path.Combine(k, "a.docx");
            Func<string, string> n = t => "<w:p><w:pPr><w:numPr><w:ilvl w:val=\"0\"/><w:numId w:val=\"3\"/></w:numPr></w:pPr><w:r><w:t>" + t + "</w:t></w:r></w:p>";
            Zip(yol, "word/document.xml", docx(p("INHALTE") + n("Ders - Giriş") + p("Birinci metin.") + p("") + p("2. Ders – Teil 1") + p("İkinci metin.") + p("Devamı.")));
            var ws = Dosyalar.WordSatirlari(yol);
            var bas = Dosyalar.Basliklar(ws, 1);
            var l = Dosyalar.Bolumle(ws, bas, vs);
            string y;
            Kontrol(bas.Count == 2 && l.Count == 2 && l[0].Baslik == "Ders - Giriş" && l[0].Aciklama == "Birinci metin." && l[1].Baslik == "Ders – Teil 1" && l[1].Aciklama == "İkinci metin.\nDevamı.", "Word: seçilen ilk başlıktan sırayla");

            var eslesme = Dosyalar.NumarayaGore(new[] { "Yol – 1. Bölüm", "Weg – Teil 2" }, new[] { "Giriş 01", "Giriş 02", "Bölüm 01", "Bölüm 02" });
            Kontrol(string.Join(",", eslesme) == "2,3", "Excel: Bölüm 01 = 1. Bölüm, Giriş atlanıyor " + string.Join(",", eslesme));

            // Numaraya göre eşleştirme
            var basliklar = new[] { "Yol! – Giriş", "Yol! – Temel Hususlar", "Yol! – 1. Bölüm", "Yol! – 2. Bölüm" };
            var e1 = Dosyalar.NumarayaGore(new[] { "Yol! – 1. Bölüm", "Yol! – 2. Bölüm", "Yol! – 3. Bölüm", "Yol Giriş" }, basliklar);
            Kontrol(string.Join(",", e1) == "2,3,-1,0", "Word: numaraya göre eşleşme " + string.Join(",", e1));
            e1 = Dosyalar.NumarayaGore(new[] { "Weg - Teil 2", "Weg Teil 1" }, new[] { "3. Weg – Einführung", "4. Weg – Teil 1", "5. Weg – Teil 2" });
            Kontrol(string.Join(",", e1) == "2,1", "Word: Teil numarası liste numarasından önce " + string.Join(",", e1));
            Zip(yol, "word/document.xml", docx(n("Ders – 1. Bölüm") + p("1. Bölümde anlatılan.") + n("Ders – 2. Bölüm") + p("Metin.")));
            Kontrol(Dosyalar.Basliklar(Dosyalar.WordSatirlari(yol), 0).Count == 2, "Word: numarayla başlayan cümle başlık sayılmıyor");

            Func<string, string, string> h = (r, t) => "<c r=\"" + r + "\" t=\"inlineStr\"><is><t>" + t + "</t></is></c>";
            var x = Path.Combine(k, "c.xlsx");
            double seri = new DateTime(2027, 3, 12).ToOADate();
            Zip(x, "xl/styles.xml", "<styleSheet><cellXfs><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/><xf numFmtId=\"20\"/></cellXfs></styleSheet>",
                "xl/worksheets/sheet1.xml", "<worksheet><sheetData><row r=\"1\">" + h("A1", "Yayın Tarihi") + h("B1", "Saat") + h("C1", "Dosya Adı") + "</row>" +
                "<row r=\"2\"><c r=\"A2\" s=\"1\"><v>" + seri + "</v></c><c r=\"B2\" s=\"2\"><v>0.75</v></c>" + h("C2", "bolum 2") + "</row>" +
                "<row r=\"3\">" + h("A3", "15.04.2027") + h("B3", "09:05") + h("C3", "Bölüm 1.mp4") + "</row></sheetData></worksheet>");
            l = Dosyalar.Excel(x, vs, out y);
            foreach (var es in l) AnaForm.Uygula(es);
            Kontrol(l.Count == 2 && vs[1].Zaman == new DateTime(2027, 3, 12, 18, 0, 0) && vs[0].Zaman == new DateTime(2027, 4, 15, 9, 5, 0), "Excel: tarih ve saat dosya adına göre");

            // İki sayfa; Türkçe sayfada Türkiye saati
            var sec = Dosyalar.ExcelTarihSatirlari(x);
            var kalan = Dosyalar.Excel(x, new List<Video> { new Video { Dosya = "z.mp4" } }, out y, 0, sec[1].Key);
            Kontrol(sec.Count == 2 && kalan.Single().Tarih == new DateTime(2027, 4, 15), "Excel: seçilen satırdan başlıyor");

            var x2 = Path.Combine(k, "d.xlsx");
            Func<string, string> sayfa = saat => "<worksheet><sheetData><row r=\"1\">" + h("A1", "Tarih") + h("B1", saat) + "</row><row r=\"2\">" + h("A2", "15.01.2027") + h("B2", "19:00") + "</row></sheetData></worksheet>";
            Zip(x2, "xl/workbook.xml", "<workbook><sheets><sheet name=\"Almanca\"/><sheet name=\"Türkçe\"/></sheets></workbook>",
                "xl/worksheets/sheet1.xml", sayfa("Almanya Saati"), "xl/worksheets/sheet2.xml", sayfa("Türkiye Saati"));
            var de = Dosyalar.Excel(x2, vs, out y, 0).Single();
            var tr = Dosyalar.Excel(x2, vs, out y, 1).Single();
            var beklenen = new DateTime(2027, 1, 15, 16, 0, 0, DateTimeKind.Utc).ToLocalTime();
            Kontrol(Dosyalar.ExcelSayfalari(x2).SequenceEqual(new[] { "Almanca", "Türkçe" }) && de.Saat == TimeSpan.FromHours(19) && tr.Tarih.Value + tr.Saat.Value == beklenen, "Excel: sayfa seçimi ve Türkiye saati");
        }
    }
}
