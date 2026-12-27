# DayWell

[![Testler](https://github.com/edapekdurlanp/DayWell/actions/workflows/ci.yml/badge.svg)](https://github.com/edapekdurlanp/DayWell/actions/workflows/ci.yml)

Gününü planlayan bir takvim. Derslerini ve toplantılarını girersin, yapman gereken işlerin süresini ve son gününü yazarsın, DayWell de bu işleri boş saatlerine yerleştirir. Araya yeni bir şey girerse önce yeni planı gösterir, sen onaylamadan hiçbir işi taşımaz. Tarayıcıda açılır; Windows, macOS, Linux, Android ve Google TV'de internet olmadan da çalışan bir uygulamadır.

**[DayWell'i tarayıcıda aç](https://daywell-py5k.onrender.com)** ve "Üye olmadan dene"ye bas. Ücretsiz sunucuda durduğu için, bir süredir kimse girmediyse ilk açılış 20 saniye ile bir dakika arası sürer.

![Masa takviminin yaprağı döner, deneme takvimi açılır, saat 14:00 için bir toplantı eklenir ve DayWell'in önerdiği yeni plan onaylanır](docs/images/daywell.webp)

## Dene

Canlı sürüm: [uygulama](https://daywell-py5k.onrender.com) ve [API belgesi](https://daywell-py5k.onrender.com/docs). Orada e-posta gönderimi henüz kapalı, bu yüzden hatırlatma gelmez.

Hepsini kendi bilgisayarında denemek için, Docker kuruluysa tek komut yeter:

```sh
docker compose up --build
```

| Adres | Ne var |
| --- | --- |
| <http://localhost:8080> | Uygulama. "Üye olmadan dene" düğmesi örnek kayıtlarla dolu bir takvim açar. |
| <http://localhost:8080/docs> | API belgesi |
| <http://localhost:8025> | Uygulamanın gönderdiği e-postalar. Yerelde hiçbiri dışarı çıkmaz. |

## Neler yapıyor

- **Planlama.** Her iş, son günü bitmeden önceki en erken boş saate yerleşir, gerekirse parçalara bölünür. Sığmayan iş sessizce atlanmaz, ne kadarına yer kalmadığı yazılır.
- **Önce sormak.** Yerleşmiş bir işin taşınması gerekiyorsa DayWell eski ve yeni saatini gösterir. Öneriyi uygulayabilir, sonra geri alabilir ya da "Böyle kalsın" diyebilirsin.
- **Tekrarlayan etkinlikler.** Günlük, haftalık, aylık ve yıllık. Tek bir gün, diğerlerine dokunmadan değiştirilebilir ya da silinebilir.
- **E-posta hatırlatmaları.** Etkinlikten 5 dakika ile 7 gün öncesi arasında.
- **İnternetsiz.** Uygulamada takvim cihazın kendisinde durur. Üyelik istemez, bağlantı yokken de planlar. Giriş yapılınca bütün cihazlar aynı takvimi gösterir, bağlantı yokken yapılanlar sonradan gönderilir.
- **Hesap.** Üyelik, e-posta onayı, şifre yenileme ve hesabı silme. Üye olmadan açılan deneme takvimi bir gün sonra silinir.
- **Masa takvimi.** Yaprağı köşesinden çevrilen üç boyutlu bir takvim. Yaprak dönerken kâğıt sesi duyulur, bir güne tıklayınca takvim yaklaşır. Arka planın rengi ve ses "Görünüm" düğmesinden değişir. Üç boyutlu çizim yapamayan tarayıcıda yerini düz bir takvim alır. Telefonda, klavyeyle ve televizyon kumandasıyla da kullanılır.

## Kodda nereye bakmalı

Projenin asıl konusu arka taraf. Aşağıdakiler en çok düşünülen yerler:

| Konu | Nasıl çözüldü | Kod |
| --- | --- | --- |
| Planlama kuralları | Veritabanını, saati ve ağı bilmeyen saf bir fonksiyon. Aynı girdi hep aynı planı verir. Kurallar, rastgele üretilen binlerce takvimle de sınanır. | [Planner](src/DayWell.Planning/Planner.cs), [Draft](src/DayWell.Planning/Draft.cs), [testi](tests/DayWell.Planning.Tests/PlannerInvariantTests.cs) |
| Aynı anda gelen istekler | Her değişiklik önce kullanıcının takvim satırını `SELECT ... FOR UPDATE` ile kilitler. Aynı kişinin istekleri sıraya girer, farklı kişiler birbirini beklemez. | [CalendarWriter](src/DayWell.Api/Calendars/CalendarWriter.cs) |
| Eskiyen öneri | Takvim değişince öneri yeniden hesaplanır. Eskisini onaylamaya çalışan istek `409 Conflict` alır, kimse görmediği bir planı onaylamış olmaz. | [UserCalendar.Plan](src/DayWell.Core/UserCalendar.Plan.cs), [testi](tests/DayWell.Api.Tests/ProposalTests.cs) |
| İnternetsiz çalışmak | Takvimin C# kodu tektir. Sunucuda doğrudan, uygulamada WebAssembly olarak çalışır, bu yüzden aynı istek iki yerde de aynı cevabı alır. | [UserCalendar](src/DayWell.Core/UserCalendar.cs), [CalendarApi](src/DayWell.Core/Devices/CalendarApi.cs), [device.ts](web/src/device/device.ts) |
| Eşitleme | Uygulama takvimin son halini değil, yapılan işlemleri sırayla gönderir, sunucu onları kendi takviminde yeniden yapar. İşlemler numaralıdır, bu yüzden cevabı yolda kaybolan istek ikinci kez gelse de iki kez yapılmaz. | [DeviceEndpoints](src/DayWell.Api/Devices/DeviceEndpoints.cs), [OfflineCalendar](src/DayWell.Core/Devices/OfflineCalendar.cs), [testi](tests/DayWell.Api.Tests/SyncInvariantTests.cs) |
| Her sistem için uygulama | Tauri aynı sayfayı her sistemin kendi web görünümünde açar. GitHub uygulamaları derler, temiz bir Windows, macOS, Linux, Android ve Google TV'ye kurar ve internet yokken bir iş planlatıp yeniden açarak dener. | [app](app), [apps.yml](.github/workflows/apps.yml), [denemesi](app/test/try.mjs) |
| Tekrarlar | Veritabanında günler değil, kural durur. Günler yalnızca sorulan tarih aralığı için hesaplanır. | [Recurrence](src/DayWell.Planning/Recurrence.cs), [CalendarEvent](src/DayWell.Core/Events/CalendarEvent.cs) |
| Saat dilimleri | Etkinlikler kullanıcının duvar saatiyle saklanır. Yaz saati değişse de 09:00 dersi 09:00'da kalır. | [TimeZones](src/DayWell.Core/Common/TimeZones.cs), [JsonFormats](src/DayWell.Core/Common/JsonFormats.cs) |
| Hatırlatmalar | İşçi sıradaki hatırlatmaya kadar uyur, veritabanını sürekli yoklamaz. `SKIP LOCKED` sayesinde iki sunucu aynı e-postayı göndermez. Gönderim başarısız olursa artan aralıklarla yeniden dener. Uyuyan ücretsiz sunucuyu, e-postaları da gönderen bir Google betiği zamanında uyandırır. | [ReminderSender](src/DayWell.Api/Reminders/ReminderSender.cs), [ReminderWorker](src/DayWell.Api/Reminders/ReminderWorker.cs), [Code.js](mailer/Code.js) |
| Güvenlik | Oturum, sayfadaki kodun okuyamadığı ve başka sitelerin kullanamadığı bir çerezde durur. Giriş denemeleri sınırlıdır. | [AccountEndpoints](src/DayWell.Api/Accounts/AccountEndpoints.cs), [WebApp](src/DayWell.Api/Common/WebApp.cs), [testi](tests/DayWell.Api.Tests/SecurityTests.cs) |
| Testler | API testleri uygulamanın tamamını gerçek bir PostgreSQL ile çalıştırır ve HTTP üzerinden konuşur. | [DayWellApp](tests/DayWell.Api.Tests/Support/DayWellApp.cs), [ReminderTests](tests/DayWell.Api.Tests/ReminderTests.cs) |

Kuralların tamamı, veri modeli ve kararların gerekçeleri [tasarım belgesinde](docs/tasarim.md).

## Mimari

```mermaid
flowchart LR
    B["Tarayıcı<br>React, three.js"] -->|"/api"| A["ASP.NET Core<br>API ve web sayfası"]
    U["Uygulama<br>aynı sayfa, cihazda duran takvim"] -->|"/api/sync"| A
    A --> C["DayWell.Core<br>takvim"]
    U -->|"WebAssembly"| C
    C --> P["DayWell.Planning<br>planlama kuralları"]
    A --> D[("PostgreSQL")]
    W["Hatırlatma işçisi"] --> D
    W --> M["Google betiği<br>e-posta ve çalar saat"]
```

| Klasör | İçinde ne var |
| --- | --- |
| [src/DayWell.Planning](src/DayWell.Planning) | Planlayıcı ve tekrar kuralları |
| [src/DayWell.Core](src/DayWell.Core) | Takvim: etkinlikler, işler, öneriler. Hem sunucu hem uygulamalar kullanır |
| [src/DayWell.Api](src/DayWell.Api) | API, veritabanı, eşitleme, hatırlatmalar ve e-posta (C#, ASP.NET Core 10, EF Core) |
| [src/DayWell.Device](src/DayWell.Device) | Takvimin uygulamalar için WebAssembly'ye çevrilen hali |
| [web](web) | Arayüz ve üç boyutlu takvim (TypeScript, React, three.js) |
| [app](app) | Windows, macOS, Linux, Android ve Google TV uygulamaları (Tauri) |
| [mailer](mailer) | E-postaları gönderen ve sunucuyu uyandıran betik (Google Apps Script) |
| [tests](tests) | Planlayıcı ve API testleri |

## Geliştirme

.NET 10 SDK, Node.js 24 ve Docker gerekir. Üç ayrı terminalde:

```sh
docker compose up db mail             # veritabanı ve e-posta yakalayıcı
dotnet run --project src/DayWell.Api  # API, http://localhost:5114
cd web && npm install && npm run dev  # arayüz, http://localhost:5173
```

İnternetsiz çalışan hali <http://localhost:5173/app/> adresinde açılır. Bunun için önce `web` klasöründe `npm run engine` takvimi WebAssembly'ye çevirir. Masaüstü uygulaması olarak açmak için, Rust kuruluysa, `app` klasöründe `npm install && npx tauri dev` yeter.

Testler:

```sh
dotnet test                           # Docker açık olmalı
node --test mailer/Code.test.mjs
cd web && npm test
```

Aynı testler GitHub'da her değişiklikte yeniden çalışır. Orada ayrıca sunucu Docker ile kurulup denenir.

## Yayına alma

Uygulama tek bir Docker imajıdır, her yerde çalışır. Ücretsiz bir kurulum için Render (sunucu) ve Neon (veritabanı) yeter, [render.yaml](render.yaml) buna göre hazır:

1. [Neon](https://neon.com)'da bir proje aç ve `postgresql://` ile başlayan adresini kopyala. "Connection pooling" kapalı olsun.
2. [Render](https://render.com)'da **New > Blueprint** ile bu depoyu seç ve sorduğu değerleri gir:

   | Değer | Ne yazılır |
   | --- | --- |
   | `ConnectionStrings__Database` | Neon'dan kopyalanan adres |
   | `Email__Provider` | Şimdilik `Log`: e-posta gönderilmez, hatırlatma seçeneği gizlenir |
   | `Email__GoogleScriptUrl`, `Email__GoogleScriptSecret` | Boş bırak, aşağıda doldurulacak |

Bundan sonra `main` dalındaki her değişiklik, testleri geçerse kendiliğinden yayına girer. Ücretsiz sunucu 15 dakika boyunca kimse girmezse uyur, sonraki ilk açılış 20 saniye ile bir dakika arası sürer.

### E-postalar

Ücretsiz sunucular e-posta portlarını kapatır. Bu yüzden e-postaları bir Google hesabında çalışan küçük bir betik gönderir: [mailer/Code.js](mailer/Code.js). Aynı betik, uyuyan sunucuyu sıradaki hatırlatmadan önce uyandırır. Google günde 100 alıcıya izin verir.

1. Yalnızca DayWell için yeni bir Gmail hesabı aç. E-postaları alanlar bu adresi görür.
2. Bu hesapla [script.google.com](https://script.google.com)'da yeni bir proje aç. Düzenleyicideki her şeyi sil, yerine `mailer/Code.js` dosyasının tamamını yapıştır ve kaydet.
3. Üstteki listeden `setUp` fonksiyonunu seç ve **Run** (Çalıştır) düğmesine bas. Google izin ister. "Google bu uygulamayı doğrulamadı" uyarısı normaldir, çünkü uygulamanın sahibi sensin: gelişmiş seçenekleri açıp projeye git ve izin ver. Alttaki günlükte `Email__GoogleScriptSecret = ...` satırı çıkar.
4. **Deploy > New deployment** (Dağıt > Yeni dağıtım) menüsünde tür olarak **Web app** seç. "Execute as" **Me** (Ben), "Who has access" **Anyone** (Herkes) olsun. Çıkan `/exec` ile biten adresi tarayıcıda aç: `DayWell mailer: ready` yazıyorsa hazırdır.
5. Render'da servisin **Environment** sayfasında şu üç değeri gir ve kaydet:

   | Key | Value |
   | --- | --- |
   | `Email__Provider` | `GoogleScript` |
   | `Email__GoogleScriptUrl` | 4. adımdaki adres |
   | `Email__GoogleScriptSecret` | 3. adımda günlükte yazan şifre |

### Uygulamalar

`v1.1.0` gibi bir etiket (tag) gönderilince GitHub uygulamaları derler, dener ve [Releases](https://github.com/edapekdurlanp/DayWell/releases) sayfasında bir taslak hazırlar. Taslağı yayınlamak elle yapılır.

- Sürüm numarası [tauri.conf.json](app/src-tauri/tauri.conf.json) dosyasındadır, açıklaması [release-notes.md](app/release-notes.md) dosyasında.
- Android uygulamasını imzalayan anahtar depoda değil, GitHub'daki gizli değerlerde durur: `ANDROID_KEY_BASE64` ve `ANDROID_KEY_PASSWORD`. Anahtar kaybolursa telefonlar yeni sürümü eskisinin üzerine kurmaz.
- Uygulamalar sunucunun adresini bilir. Sunucu taşınırsa adres [place.ts](web/src/device/place.ts) ve [tauri.conf.json](app/src-tauri/tauri.conf.json) dosyalarında değişir.

## In English

DayWell is a calendar that plans your day. You enter fixed events and tasks with a duration and a deadline, and it places the tasks into your free time. When something new gets in the way, it shows what would move and waits for your approval. The backend is C# (ASP.NET Core 10, EF Core, PostgreSQL), the frontend is React with a 3D desk calendar drawn in three.js. The apps for Windows, macOS, Linux, Android and Google TV work without a connection: they run the same C# calendar as WebAssembly and sync when there is an account. Code and comments are in English, the interface is in Turkish. Open the [live app](https://daywell-py5k.onrender.com) and click "Üye olmadan dene" to try it without an account; the free server may need 20 to 60 seconds to wake up. To run it yourself, use `docker compose up --build` and open <http://localhost:8080>.

## Haklar

© 2026 Eda Pekdurlan. Tüm hakları saklıdır. Kod okunması için burada; izinsiz kopyalanamaz, değiştirilemez, yayınlanamaz ve ticari olarak kullanılamaz. Ayrıntısı [LICENSE](LICENSE) dosyasında. Kullanılan paketler kendi lisanslarına tabidir, arayüzdekilerin listesi çalışan uygulamada `/licenses.md` adresinde. Sayfa sesleri, Voltiment555'in serbestçe kullanılabilen (CC0) [Book Flip Sounds](https://opengameart.org/content/book-flip-sounds) kayıtlarından kesildi.
