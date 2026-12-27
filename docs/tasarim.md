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
3. **Yer.** Her iş, son gününden önceki en erken boş saate konur. Bloklar çeyrek saatlere oturur.
4. **Bölme.** Araya etkinlik girerse iş parçalara bölünür, hiçbir parça 30 dakikadan kısa olmaz.
5. **Az oynatma.** Yeni bir şey geldiğinde yerinde kalabilen bloklar yerinde kalır. Yalnızca çakışan dakikalar taşınır, önce aynı güne, olmazsa en erken boş saate. Bir iş yine de son gününe sığmıyorsa daha az acil işler ona yer verir, en az acil olandan başlayarak.
6. **Sabitleme.** Kullanıcının elle taşıdığı blok sabitlenir, planlayıcı ona dokunmaz.
7. **Sığmayan iş.** Sessizce atlanmaz, kaç dakikasına yer bulunamadığı gösterilir.
8. **Geçmiş.** Saati geçen blok yapılmış sayılır. Kullanıcı "Yapamadım" derse o süre yeniden planlanır.

Planlayıcı `DayWell.Planning` projesinde saf bir fonksiyondur: veritabanını, saati ve ağı bilmez. Şimdiki zamanı da girdi olarak alır, bu yüzden aynı girdi hep aynı planı verir ve kolay test edilir.

## Önce sor

Bir değişiklik kaydedilince iki adım çalışır:

1. **Doldur.** Hiçbir bloğu oynatmadan yerleşebilen işler hemen yerleşir.
2. **Yeniden düzenle.** Yerleşik bir bloğun taşınması gerekiyorsa sonuç uygulanmaz, `plan_proposals` tablosuna öneri olarak yazılır.

Kullanıcı öneriyi uygular ya da "Böyle kalsın" der. Uygulanan öneri, takvim değişmediği sürece geri alınabilir.

**Öneri ekrandayken takvim değişirse ne olur?** Her değişiklik eski öneriyi siler ve yenisini hesaplar. Eski öneriyi onaylamaya çalışan istek `409 Conflict` alır ve arayüz yeni öneriyi gösterir. Kullanıcı görmediği bir planı onaylamış olmaz.

**İki istek aynı anda gelirse?** Her yazma işlemi kullanıcının `user_calendars` satırını `SELECT ... FOR UPDATE` ile kilitler. Aynı kullanıcının değişiklikleri sıraya girer, farklı kullanıcılar birbirini beklemez.

## Zaman

Etkinlikler ve bloklar kullanıcının duvar saatiyle tutulur (`timestamp without time zone`). "Her salı 09:00" yaz saati değişse de 09:00 kalır. Dünya saatine (UTC) yalnızca hatırlatma gönderilirken çevrilir, bunun için kullanıcının saat dilimi saklanır.

## Tekrarlayan etkinlikler

Veritabanında tek satır ve bir kural durur (günlük, haftalık, aylık, yıllık, aralık, bitiş günü). Günler sorgulanan tarih aralığı için hesaplanır. Tek bir günü değiştirmek veya silmek `event_exceptions` tablosuna o tarih için bir satır ekler. Ayın 31'i gibi her ayda olmayan günler, takvim standardı RFC 5545'teki gibi atlanır.

## Hatırlatmalar

Her etkinliğin yalnızca **sıradaki** hatırlatması `event_reminders` tablosunda bekler. Gönderilince bir sonraki tekrarınki hesaplanır, böylece sonsuz tekrar eden bir etkinlik sonsuz satır üretmez.

Arka plan işçisi sıradaki hatırlatmanın saatine kadar uyur, takvim değişince uyanır. Dakikada bir sorgu atmadığı için boşta uyuyan ücretsiz veritabanlarını da uyandırmaz. Satırları `FOR UPDATE SKIP LOCKED` ile alır, bu yüzden iki sunucu çalışsa da aynı hatırlatma iki kez alınmaz. Gönderim başarısız olursa artan aralıklarla yeniden dener, etkinlik başladıysa vazgeçer. E-posta yalnızca adresini onaylamış üyelere gider.

## Mimari

```
Tarayıcı (React, three.js)
   │  /api, aynı adres, HttpOnly çerez
ASP.NET Core 10 ── DayWell.Planning (planlayıcı, tekrar kuralları)
   │        └───── arka plan: hatırlatma ve e-posta
PostgreSQL        E-posta: yerelde SMTP, canlıda Brevo API
```

- Arayüz ve API tek konteynerde, aynı adresten sunulur. Çerez `SameSite=Strict` kalabilir, CORS ayarı gerekmez.
- Oturum çerezini imzalayan anahtarlar da PostgreSQL'de durur. Yoksa her yeni sürümde herkesin oturumu kapanırdı.
- Hatalar `ProblemDetails` biçiminde ve sabit bir `code` alanıyla döner, Türkçe metni arayüz seçer.

## Değerlendirilen seçenekler

| Seçenek | Artısı | Eksisi |
| --- | --- | --- |
| **A. C# API + React** (seçilen) | Backend becerisini doğrudan gösterir, iş ilanlarıyla örtüşür, 3B takvim için three.js hazır | İki ayrı dil |
| B. C# API + Flutter Web | Arayüzde tanıdık dil | Web'de ağır açılır, 3B için olgun kütüphane yok |
| C. Rust API + React | Teknik olarak ilgi çekici | Türkiye'de ilan çok az, süre riski yüksek |

## Yayın

Ücretsiz kurulum: uygulama Render'da, veritabanı Neon'da. Render'ın kendi ücretsiz PostgreSQL'i 30 gün sonra silindiği için kullanılmadı. Ücretsiz sunucu 15 dakika ziyaretçi gelmezse uyur; ilk açılış yaklaşık bir dakika sürer ve uyurken zamanı gelen hatırlatma, sunucu uyanınca etkinlik henüz başlamadıysa gönderilir.
