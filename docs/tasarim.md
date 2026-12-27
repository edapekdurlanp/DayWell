# DayWell tasarımı

## Amaç

DayWell gününü planlayan bir web takvimi. Sabit etkinliklerini (ders, toplantı) ve yapman gereken işleri (süre ve son gün) girersin, DayWell işleri boş saatlerine yerleştirir. Sonradan araya bir şey girerse yeni bir plan önerir ve uygulamadan önce sana sorar.

Proje backend ağırlıklı: işin zor kısmı planlama kuralları, tekrarlayan etkinlikler, eş zamanlı değişiklikler ve hatırlatmalar. Arayüz sade tutuldu, açılışta üç boyutlu bir masa takvimi var.

## Kapsam

| Var | Bilerek yok |
| --- | --- |
| Üyelik, e-posta onayı, şifre yenileme, hesap silme | Ekip takvimi, paylaşım |
| Üye olmadan deneme hesabı | Google Takvim eşitlemesi |
| Tek seferlik ve tekrarlayan etkinlikler | Tüm gün süren etkinlik |
| Tekrarın tek gününü değiştirme veya silme | "Bu ve sonrakiler" düzenlemesi |
| İşleri otomatik yerleştirme ve yeniden planlama | Telefon uygulaması |
| E-posta hatırlatmaları | Anlık bildirim |

## Planlama kuralları

1. **Planlama saatleri.** İşler yalnızca kullanıcının seçtiği gün ve saatlere konur. Varsayılan: her gün 09:00-22:00, 12:00-13:00 arası boş.
2. **Sıra.** Son günü en yakın olan iş önce yerleşir. Eşitlikte önceliği yüksek olan, sonra önce eklenen kazanır.
3. **Yer.** Her iş, son günü bitmeden önceki en erken boş saate konur. Bloklar çeyrek saatlerde başlar.
4. **Bölme.** Araya etkinlik girerse iş parçalara bölünür. Planlayıcı 30 dakikadan kısa parça oluşturmaz, tamamı 15 dakika olan bir iş dışında.
5. **Az oynatma.** Yeni bir şey geldiğinde yerinde kalabilen bloklar yerinde kalır. Yalnızca çakışan dakikalar taşınır, önce aynı güne, olmazsa en erken boş saate. Bir iş yine de son gününe sığmıyorsa daha az acil işler ona yer verir, en az acil olandan başlayarak.
6. **Sabitleme.** Kullanıcının elle taşıdığı blok sabitlenir, planlayıcı ona dokunmaz.
7. **Sığmayan iş.** Sessizce atlanmaz, kaç dakikasına yer bulunamadığı gösterilir.
8. **Geçmiş.** Saati geçen blok yapılmış sayılır. Kullanıcı "Yapamadım" derse o süre yeniden planlanır.
9. **Biten iş.** "Bitti" denen işin kalan saatleri boşalır, o ana kadar harcanan süre takvimde kalır.

Planlayıcı `DayWell.Planning` projesinde saf bir fonksiyondur: veritabanını, saati ve ağı bilmez. Şimdiki zamanı da girdi olarak alır, bu yüzden aynı girdi hep aynı planı verir ve kolay test edilir.

## Önce sor

Bir değişiklik kaydedilince iki adım çalışır:

1. **Doldur.** Hiçbir bloğu oynatmadan yerleşebilen işler hemen yerleşir.
2. **Yeniden düzenle.** Yerleşik bir bloğun taşınması gerekiyorsa sonuç uygulanmaz, `plan_proposals` tablosuna öneri olarak yazılır.

Kullanıcı öneriyi uygular ya da "Böyle kalsın" der. Uygulanan öneri, takvim değişmediği sürece geri alınabilir. "Böyle kalsın" denen öneri de saklanır: kullanıcı fikrini değiştirebilir, aynı taşımalar ona ikinci kez sorulmaz.

**Öneri ekrandayken takvim değişirse ne olur?** Her değişiklikte öneri yeniden hesaplanır. Taşımalar aynıysa öneri geçerli kalır, farklıysa eskisi silinir. Silinmiş öneriyi onaylamaya çalışan istek `409 Conflict` alır ve arayüz yeni öneriyi gösterir. Kullanıcı görmediği bir planı onaylamış olmaz.

**İki istek aynı anda gelirse?** Her yazma işlemi kullanıcının `user_calendars` satırını `SELECT ... FOR UPDATE` ile kilitler. Aynı kullanıcının değişiklikleri sıraya girer, farklı kullanıcılar birbirini beklemez.

## Zaman

Etkinlikler ve bloklar kullanıcının duvar saatiyle tutulur (`timestamp without time zone`). "Her salı 09:00" yaz saati değişse de 09:00 kalır. Dünya saatine (UTC) yalnızca hatırlatma gönderilirken çevrilir, bunun için kullanıcının saat dilimi saklanır. Saatlerin ileri alındığı gece var olmayan 02:30, 03:30 sayılır.

API de aynı kurala uyar: saatler `2026-12-29T14:00` biçiminde, dilim bilgisi olmadan gidip gelir. Dilim taşıyan bir değer reddedilir, çünkü kullanıcının gördüğü saati sessizce değiştirirdi.

## Tekrarlayan etkinlikler

Veritabanında tek satır ve bir kural durur (günlük, haftalık, aylık, yıllık, aralık, bitiş günü). Günler sorgulanan tarih aralığı için hesaplanır. Tek bir günü değiştirmek veya silmek `event_exceptions` tablosuna o tarih için bir satır ekler. Ayın 31'i gibi her ayda olmayan günler, takvim standardı RFC 5545'teki gibi atlanır.

## Hatırlatmalar

Her etkinliğin yalnızca **sıradaki** hatırlatması `event_reminders` tablosunda bekler. Gönderilince bir sonraki tekrarınki hesaplanır, böylece sonsuz tekrar eden bir etkinlik sonsuz satır üretmez. E-posta yalnızca adresini onaylamış üyelere gider.

**Beklemek.** Arka plan işçisi sıradaki hatırlatmanın saatine kadar uyur, takvim değişince uyanır. Sürekli sorgu atmadığı için, boşta kalınca uyuyan ücretsiz veritabanlarını da ayakta tutmaz.

**İki sunucu.** Satır, e-posta giderken `FOR UPDATE SKIP LOCKED` ile kilitli kalır. Başka bir sunucu kilitli satırı atlar, bu yüzden aynı hatırlatmayı iki sunucu birden göndermez. O anda etkinliği değiştiren istek ise gönderimin bitmesini bekler.

**Hata.** Gönderilemeyen hatırlatma 1, 5 ve 15 dakika sonra yeniden denenir. Süresinde cevap vermeyen posta servisi de hata sayılır.

**Uyuyan sunucu.** Ücretsiz sunucu 15 dakika ziyaretçi gelmezse uyur ve uyurken hatırlatma gönderemez. Bu yüzden sıradaki hatırlatma her değiştiğinde sunucu, dışarıdaki bir çalar saate "beni 8 dakika önce uyandır" der. Çalar saat, e-postaları da gönderen Google betiğidir. Sunucuyu sürekli dürtüp uyanık tutmak da mümkündü, ama ücretsiz çalışma saatlerini boşa harcardı.

**Gecikme.** Hatırlatma yine de gecikirse, etkinlik başlamadıysa gider, başladıysa gitmez. Bu yüzden bir hatırlatma en geç etkinlikten 5 dakika öncesine kurulabilir.

## Veri modeli

```mermaid
erDiagram
    users ||--|| user_calendars : "planlama saatleri"
    users ||--o{ events : "etkinlikler"
    users ||--o{ tasks : "işler"
    users ||--o| plan_proposals : "en fazla bir öneri"
    events ||--o{ event_exceptions : "değişen günler"
    events ||--o| event_reminders : "sıradaki hatırlatma"
    tasks ||--o{ plan_blocks : "ayrılan saatler"

    user_calendars {
        uuid user_id PK
        varchar time_zone_id
        time day_start
        time day_end
        int plan_days
    }
    events {
        uuid id PK
        timestamp start
        timestamp end
        int frequency
        int interval
        date until
        int reminder_minutes
    }
    event_exceptions {
        uuid event_id PK
        date date PK
        bool is_cancelled
        timestamp start
        timestamp end
    }
    event_reminders {
        uuid event_id PK
        timestamptz due_at
        int attempts
    }
    tasks {
        uuid id PK
        int minutes
        date deadline
        int priority
        timestamptz completed_at
    }
    plan_blocks {
        uuid id PK
        timestamp start
        timestamp end
        bool is_pinned
    }
    plan_proposals {
        uuid id PK
        int status
        jsonb moves
        jsonb blocks
        jsonb previous
    }
```

Önerinin içindeki listeler hep bütün olarak yazılıp okunur, bu yüzden ayrı tablolar yerine `jsonb` olarak durur. Kullanıcı silinince ona ait her şey veritabanının silme kuralıyla birlikte gider.

## Mimari

- Arayüz ve API tek konteynerde, aynı adresten sunulur. Çerez `SameSite=Strict` kalabilir, CORS ayarı gerekmez.
- Oturum çerezini şifreleyen anahtarlar da PostgreSQL'de durur. Yoksa her yeni sürümde herkesin oturumu kapanırdı.
- Hatalar `ProblemDetails` biçiminde ve sabit bir `code` alanıyla döner, Türkçe metni arayüz seçer.
- E-posta yerelde SMTP ile gider. Ücretsiz sunucularda SMTP portları kapalı olduğu için canlıda bir Google hesabında çalışan küçük bir betiğe HTTPS ile verilir, betik onu Gmail'den gönderir. İkisi de aynı arayüzün (`IMailer`) arkasındadır. Hazır posta servisleri kendi alan adını şart koştuğu için seçilmedi.

## Güvenlik

- Oturum çerezi `HttpOnly` ve `SameSite=Strict`: sayfadaki kod okuyamaz, başka bir site onunla istek gönderemez.
- Şifre isteyen ve e-posta gönderen uçlar ziyaretçi adresi başına sınırlıdır. Arka arkaya beş yanlış şifre hesabı beş dakika kilitler.
- Ziyaretçinin adresi, Render'ın önündeki Cloudflare'in yazdığı `CF-Connecting-IP` başlığından okunur. `X-Forwarded-For` başlığını ziyaretçi de doldurabildiği için o kullanılmaz.
- Şifre yenileme, adreste hesap olsun olmasın aynı cevabı verir. E-posta kuyruğa bırakılır, cevap onun gönderilmesini beklemez.
- E-postalardaki bağlantılar isteğin `Host` başlığından değil ayardan üretilir. Sahte bir başlıkla başka siteye giden bağlantı üretilemez.
- E-posta betiği yalnızca sunucunun bildiği bir şifreyle çalışır. Şifre betiğin kendi ayarlarında ve sunucunun ortam değişkeninde durur, depoda değil.
- İçerik güvenliği politikası (CSP) yalnızca sitenin kendi dosyalarını çalıştırır.

## Küçük sunucuda çalışmak

Ücretsiz sunucuda işlemcinin onda biri ve 512 MB bellek var. Aynı sınırlarla yerelde ölçüldü:

- Kod önceden derlenir (ReadyToRun), sunucu 18-25 saniyede açılır.
- Sunucu açılınca kendi ilk misafiri olur ve hemen çıkar. Yoksa ilk gerçek ziyaretçi "Üye olmadan dene" dedikten sonra 5-10 saniye beklerdi. Isındıktan sonra bu 0,3 saniye sürüyor.
- Neon kullanılmayan veritabanını beş dakika sonra uyutur ve açık bağlantıları koparır. Sunucu boş bağlantıları iki dakika dolmadan kendisi kapatır, böylece sonraki istek ölü bir bağlantıya denk gelmez.

## Değerlendirilen seçenekler

| Seçenek | Artısı | Eksisi |
| --- | --- | --- |
| **A. C# API + React** (seçilen) | Backend becerisini doğrudan gösterir, iş ilanlarıyla örtüşür, 3B takvim için three.js hazır | İki ayrı dil |
| B. C# API + Flutter Web | Arayüzde tanıdık dil | Web'de ağır açılır, 3B için olgun kütüphane yok |
| C. Rust API + React | Teknik olarak ilgi çekici | Türkiye'de ilan çok az, süre riski yüksek |

## Yayın

Ücretsiz kurulum: uygulama Render'da, veritabanı Neon'da. Render'ın kendi ücretsiz PostgreSQL'i 30 gün sonra silindiği için kullanılmadı. Ücretsiz sunucu 15 dakika ziyaretçi gelmezse uyur, sonraki ilk açılış 20 saniye ile bir dakika arası sürer. E-posta betiği kuruluysa sunucu hatırlatmalardan önce uyandırılır.
