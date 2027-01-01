# Technoscope Uploader Kılavuzu

## Kullanım
1. Videolar bölümünde "Video Ekle" ya da "Klasör Ekle".
2. Videoyu seçin: başlık, açıklama, tarih (kutuyu işaretleyin), saat, platform ve YouTube oynatma listesi.
3. İsterseniz "Word'den Açıklama Al" ve "Excel'den Tarih Al" (aşağıda). Aktarmadan önce ne yazılacağı gösterilir.
4. "Seçilenleri Gönder": kutusu işaretli ve henüz gönderilmemiş bütün videolar gider (önce kaç video olduğu sorulur).
5. Birden çok videoyu Shift ile (hepsini Ctrl+A ile) seçince platform kutuları ve oynatma listesi hepsine uygulanır.

## Sekmeler
Facebook'a bağlanınca her Sayfa için bir sekme açılır; sekmedeki videolar o Sayfaya gider. Adını değiştirmek için sekmeye çift tıklayın. "+" yeni sekme ekler (birden çok Sayfanız varsa hangisine göndereceği sorulur). Aynı videoyu iki sekmeye ekleyip iki Sayfaya gönderebilirsiniz. Başka sekmede sırada bekleyen videolar da program açıkken gönderilir. "Seçilenleri Gönder" yalnız açık sekmeyi gönderir; "Yüklemeyi Durdur" bütün sekmeleri durdurur.

## Yüklüleri Kontrol Et
YouTube, Facebook ve Instagram'daki videolarınızla başlık / dosya adı / yazı karşılaştırılır. Onaylarsanız bulunanlar "yüklü" işaretlenir. "YouTube Tarihi", "Facebook Tarihi" ve "Instagram Tarihi" sütunları o platformdaki tarihi gösterir; bu tarihler de kontrol sırasında okunur. YouTube ve Facebook aynı tarihteyse "Yayın Tarihi" sütunu o olur. Farklıysa videoyu seçip doğru tarihi yazın ve "Tarihi Güncelle"ye basın. Facebook'ta planlanmış, henüz yayınlanmamış videolar listede çıkmayabilir.
Yükleme sürerken başka videolarla çalışabilirsiniz.

## Ne zaman program açık olmalı?
- YouTube: video hemen yüklenir, YouTube seçtiğiniz saatte kendisi yayınlar.
- Facebook: 6 aya kadar olanlar hemen yüklenip planlanır. Facebook reddederse 29 gün kala gönderilir; o durumda program açık olmalı.
- Instagram: planlama yok. Program o saatte açık olmalı.
- Saati geçmiş video, size sorulmadan gönderilmez.

## Yüklemeyi Durdur
Yükleme sürerken ya da sırada video varken altta çıkar. Süren yüklemeyi keser, sıradakileri iptal eder; kutu işaretleri kalır.

## Excel'den tarih
Sayfa ve başlangıç satırından sonra tablo açılır: "Bölüm 01" → "1. Bölüm" gibi numaraya göre eşleşir; kutudan değiştirin ya da "(boş)" seçin. Yüklenmiş ve "Kontrol et" videoların tarihi de düzelir; platformdaki tarih için "Tarihi Güncelle"ye basın.

## Sıralama
"Video" başlığına tıklayınca liste ada göre, "Yayın Tarihi" başlığına tıklayınca tarihe göre dizilir.

## Tarihi Güncelle
Yüklenmiş, henüz yayınlanmamış videoyu seçip tarih ya da saati değiştirin, "Tarihi Güncelle"ye basın; YouTube ve Facebook'taki planlanan tarih değişir.

## Word ve Excel düzeni
- Word: satırlar listelenir. İLK başlık satırına tıklayın; devamındaki başlıklar işaretlenir. Başlığın altındaki metin açıklama olur. Sonra tablo açılır: video adındaki numara aynı numaralı başlıkla eşleşir ("3. Bölüm.mov" → "3. Bölüm"); istediğinizi kutudan değiştirin ya da "(boş)" seçin. "Aktar"a basana kadar hiçbir şey yazılmaz.
- Excel: birden çok sayfa varsa hangisinden alınacağı sorulur. Sonra ilk videonun satırına tıklarsınız; tarihler o satırdan sırayla verilir. Sütun başlıkları Tarih ve Saat (istersen Dosya, Başlık, Açıklama).
- Saat sütununun başlığı "Türkiye Saati" ise saatler bilgisayarınızın saatine çevrilir (ör. 19:00 kışın 17:00, yazın 18:00).

## YouTube bağlantısı (Google JSON)
1. console.cloud.google.com adresinde bir proje açın.
2. "APIs & Services > Library": YouTube Data API v3'ü etkinleştirin.
3. "OAuth consent screen" (Google Auth Platform): uygulama adını yazın, kullanıcı türü External. Sonra "Publish app" ile "In production" yapın; test durumunda izin 7 günde bir düşer.
4. "Credentials > Create credentials > OAuth client ID", tür: Desktop app. JSON dosyasını indirin.
5. Programda YouTube bölümü: "JSON Dosyasını Seç", sonra "YouTube'a Bağlan".
"Google hasn't verified this app" uyarısında "Advanced" ve ardından "Go to ..." seçin.
**Önemli:** Google denetiminden geçmemiş projeyle yüklenen videolar YouTube'da gizli kalır, planlanan saatte de açılmaz. Denetim başvurusu: support.google.com/youtube/contact/yt_api_form
Google günlük yükleme sayısını da sınırlar.

## Facebook ve Instagram bağlantısı
1. developers.facebook.com > My Apps > Create App (işletme / Business türü).
2. App settings > Basic: "App ID" ve "App Secret" değerlerini programa yazın.
3. Tools > Graph API Explorer: uygulamanızı seçin, şu izinleri ekleyin:
pages_show_list, pages_read_engagement, pages_manage_posts, publish_video, instagram_basic, instagram_content_publish, business_management
4. "Generate Access Token" ile izin verin, Sayfalarınızı (iki Sayfanız varsa ikisini de) ve Instagram hesabınızı işaretleyin. Jetonu programa yapıştırın.
5. "Facebook'a Bağlan". Her Sayfanız için bir sekme açılır. İki Sayfayı aynı Facebook hesabı yönetiyorsa bir kez bağlanmak yeter.
Instagram, sekmenin Sayfasına bağlı hesaba gönderilir.
Bir kez bağlanmanız yeter. Şifrenizi değiştirirseniz ya da uygulamanın iznini kaldırırsanız 3-5. adımları tekrarlayın.
Uygulama "Development" durumundayken gönderiler yalnız size görünebilir; herkese açık olması için uygulamayı "Live" yapın, Meta ek onay isteyebilir.

## Aynı video iki kez yüklenmez
Program yüklediği videoları hatırlar (adı değişse bile) ve ikinci kez yüklemeden önce sorar.
Ayarlar ve liste %APPDATA%\TechnoscopeUploader klasöründedir. Gizli anahtarlar Windows kullanıcınıza şifrelenir.
