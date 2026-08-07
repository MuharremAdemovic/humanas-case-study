# Submission write-up

**Repo:** _(private repo URL'ini buraya ekle)_
**Stack:** C# / .NET 10, ASP.NET Core Minimal API

## 1. The gaps you filled in

### Required vs. optional fields

Üçü de (`name`, `headline`, `skills`) zorunlu; opsiyonel alan koymadım.

Gerekçe: bu profilin tek amacı **paylaşılmak**. Headline'ı veya skill'i olmayan bir profil, paylaşıldığında karşı tarafa hiçbir şey söylemeyen boş bir link demek. "Eksik veriyle de kaydedelim, sonra doldurur" yaklaşımı, bir güncelleme yolu olmadığı için (aşağıya bakınız) burada kalıcı olarak boş profiller üretirdi.

Detaylar:

- Validation **tüm hataları birden** döner, ilk hatada durmaz — kullanıcı üç kez deneme yapmasın.
- `name` ve `headline` trim'lenir; `skills` içindeki boş/whitespace elemanlar atılır.
- `skills: [""]` özellikle reddedilir. Store bu elemanları filtrelediği için, sadece "liste boş değil" kontrolü profili sıfır skill'le kaydettirirdi — yani validation'ın verdiği garanti sessizce bozulurdu.
- Validation `CreateProfileRequest` üzerinde yaşıyor, ama **store da kendisi çağırıyor**. Store, çağıranın doğrulama yaptığına güvenmiyor: içerideki `request.Name!` gibi null-forgiving ifadeler ancak bu guard varsa gerçekten güvenli. Yarın biri endpoint dışından store'u çağırdığında sessiz bir `NullReferenceException` yerine net bir hata alsın istedim.

### Aynı profil için tekrar link: her seferinde yeni ID

Her `POST /profiles` yeni bir ID üretir. Eski linki geri vermiyorum.

Gerekçe: login veya e-posta olmadan iki isteğin **aynı kişi** olduğunu güvenilir şekilde bilemem. Elimdeki tek sinyal isim eşleşmesi olurdu ve bu, aynı isimli iki farklı insanın profilini sessizce birbirine bağlardı — kullanıcının fark bile etmeyeceği, geri alınamaz bir veri sızıntısı. Ara sıra duplicate profil oluşması, yanlış merge'den kat kat ucuz.

Bunun bedeli: bir linki güncellemenin veya geri çekmenin yolu yok. Bilinçli bir takas ve zaten sıradaki iş (bölüm 2).

### Shareable ID'nin şekli

10 karakter, 57 harflik özel bir alfabeden, kriptografik RNG ile:

```
23456789abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ
```

- **Tahmin edilemez olmalı.** Link'i bilen herkes profili görebiliyor, yani ID pratikte tek erişim kontrolü. Artan sayı (`/p/1`, `/p/2`) kullansaydım herkes tüm profilleri sırayla gezebilirdi. `Random` yerine `RandomNumberGenerator` kullanmamın sebebi de bu — `Random` tohumdan tahmin edilebilir.
- **Ne kadar?** 57^10 ≈ 3.6 × 10^17, yaklaşık **58 bit**. Kaba kuvvetle bulunması pratikte imkânsız, ama URL'de hâlâ kısa.
- **Neden GUID değil?** 36 karakter, paylaşılan bir linkte çirkin, ve versiyonuna göre oluşturma zamanı gibi bilgi sızdırabiliyor. Kazandıracağı ekstra entropiye burada ihtiyacım yok.
- **Karışan karakterler yok.** `0/O`, `1/l/I` alfabeden çıkarıldı. Bu link telefonda okunacak veya elle yazılacak olursa hata payı düşsün diye.

Açıkça söylemek gerekirse bu bir **capability link** modeli: link'i ele geçiren profili görür. Halka açık paylaşılmak üzere tasarlanmış bir profil için doğru model, ama "gizli" demek değil.

## 2. What's next

**Oluşturma anında bir edit/revoke token'ı döndürmek** — yani `POST /profiles` yanıtına, sahibinin profili güncellemesini veya silmesini sağlayan ikinci bir gizli anahtar eklemek.

Neden ilk bu: şu anda paylaşılan bir link **kalıcı ve geri alınamaz**. Yanlış yazılmış bir başlık, artık paylaşmak istemediğin bir profil, yanlış kişiye giden bir link — hiçbirinin çözümü yok. Ve asıl mesele şu: bu özellik yarın eklenirse bile, **bugüne kadar oluşturulmuş her profil kalıcı olarak revoke edilemez kalır**, çünkü onların token'ı hiç üretilmedi. Geriye dönük olarak kapatılamayan tek boşluk bu.

Listedeki diğer işler (testler, gerçek veritabanı, arama, sayfalama) sonradan sancısız eklenebiliyor — hiçbiri mevcut veriyi kalıcı olarak sakat bırakmıyor. Bu yüzden sıralamada öne aldım.

Hemen ardından gelecekler: store için birkaç test (özellikle eşzamanlı `Create` ve bozuk dosyadan kurtarma yolları), sonra alan uzunluğu limitleri ve `POST` için rate limiting — şu an tek bir istemci diski doldurabilir.

## 3. AI tools

Evet — Claude Code kullandım.

**Kendim yaptığım kısım:** veri modeli, store'un tasarımı ve yukarıdaki üç kararın hepsi (dosyaya persist etme, her seferinde yeni ID, ID alfabesi ve uzunluğu). Bunların gerekçelerini kod içine yorum olarak da yazdım.

**AI'a yaptırdığım kısım:** kodun hata taraması, endpoint katmanı, HTML görünüm ve Swagger entegrasyonu. Tarama işe yaradı — projenin o an **derlenmediğini** (eksik `using`), `.sln` dosyasının configuration blokları boş olduğu için `dotnet build`'in hiçbir şey derlemeden "başarılı" dediğini, ve `skills: [""]` validation açığını bu turda yakaladık.

**Değiştirdiğim / reddettiğim şeyler:**

- Üretilen HTML görünümünde profil adı `<title>` içinde **çift encode** ediliyordu (`&amp;lt;script&amp;gt;`), çünkü zaten encode edilmiş metin bir kez daha encode ediliyordu. Manuel testte yakalayıp ham değeri geçirecek şekilde düzelttim.
- CSS'in süslü parantezleri C# raw string interpolation'ıyla çakışıyordu; `$$"""` + `{{ }}` biçimine geçirdim.
- Swagger için gelen `Microsoft.AspNetCore.OpenApi` paketi, transitive olarak açığı bilinen bir `Microsoft.OpenApi` 2.0.0 sürümü çekiyordu ([GHSA-v5pm-xwqc-g5wc](https://github.com/advisories/GHSA-v5pm-xwqc-g5wc)). Uyarıyı görmezden gelmek yerine explicit referansla 2.11.0'a sabitledim.
- Store'a validation guard'ı eklenmesi benim ısrarımdı; "endpoint zaten doğruluyor" gerekçesiyle atlanabilirdi ama o zaman `Name!` ifadelerinin güvenliği çağırana bağlı kalıyordu.

Genel yaklaşımım: AI'ın ürettiği her şeyi çalıştırıp test ettim. Yukarıdaki üç hata da ancak gerçekten çalıştırıp çıktıya baktığım için ortaya çıktı, okuyarak fark edilmezlerdi.

## 4. Optional — 10.000 profil, %100 inceleme kapasitesi

Rastgele %1 seçmezdim. Rastgele örneklem "sistem genel olarak ne durumda" sorusunu cevaplar; benim cevaplamam gereken soru ise "bu geceki 100 incelemeyi nereye harcarsam en çok zarar önlerim".

**Önce havuzu daraltırdım.** İnceleme sırası, insan gözü gerektirmeyen şeylere harcanmamalı. Otomatik olarak yakalanabilecekler: birebir kopya metinler, anlamsız/klavye ezmesi içerik, aynı IP veya dakikalar içindeki toplu kayıtlar, injection denemeleri, imkânsız tarihler. Bunlar zaten kural bazlı elenir, insana gitmez.

**Sonra beklenen zarara göre sıralardım.** Öncelik = yanlış olma olasılığı × yanlışsa maliyeti. İkinci çarpan çoğu zaman ihmal ediliyor: hiç kimsenin açmadığı bozuk bir profil neredeyse bedava, ama bir işe başvuruda kullanılan veya çok tıklanan bir profildeki hata gerçek bir karara bulaşır. Yani trafiği ve kullanımı olan profiller listenin üstüne çıkar.

**%100'ün tamamını en şüphelilere vermezdim.** Yaklaşık 15-20'sini rastgele örneklem olarak ayırırdım. Sebebi ölçüm: otomatik filtrelerimin **kaçırdıklarını** öğrenmenin başka yolu yok. Sadece "şüpheli" işaretlenenlere bakarsam, her incelemede filtrelerimin zaten haklı olduğunu doğrularım ve yanlış negatif oranımı hiç bilemem. O rastgele dilim, sistemin körlüğünü ölçen tek şey.

**Ve sonucu geri beslerdim.** 100 incelemenin her biri etiketli veri; ertesi geceki sıralama bu etiketlerle daha isabetli olur. Tek seferlik bir tarama değil, kalibre olan bir döngü.

**Son olarak, en çok önemsediğim nokta:** "olağandışı", "hatalı" demek değil. Ana dili farklı olan, alışılmadık bir kariyer geçmişi olan, kalıba uymayan bir isim taşıyan profiller anomali tespitine kolayca takılır. Böyle bir sıralamayı dikkatsizce kurarsam, sistem tam da platformun önünü açmayı hedeflediği insanları orantısız biçimde incelemeye/reddetmeye başlar — üstelik bunu "tarafsız algoritma" görüntüsü altında yapar. Bu yüzden otomatik sinyalleri **nesnel olarak doğrulanabilir** şeylere dayandırırdım (kopya metin, injection, tutarsız tarih), "tuhaf görünüyor" sezgisine değil. Ayrıca inceleme sonuçlarının demografik dağılımını takip ederdim: bir grup sistematik olarak daha çok işaretleniyorsa, sorun büyük ihtimalle o grupta değil, filtremdedir.

---

## Nasıl çalıştırılır

```bash
cd src
dotnet run
```

Tarayıcı http://localhost:5211/swagger adresine açılır. Durdurmak için `Ctrl+C`.

| Endpoint | Açıklama |
|---|---|
| `POST /profiles` | Profil oluşturur, paylaşılabilir link döner (201) |
| `GET /p/{id}` | Paylaşılan link — profili HTML olarak gösterir |
| `GET /profiles/{id}` | Aynı profilin JSON hali |

```bash
curl -X POST http://localhost:5211/profiles \
  -H 'Content-Type: application/json' \
  -d '{"name":"Ada Lovelace","headline":"Mathematician","skills":["Analysis","Algorithms"]}'
```

Veri `src/profiles.json` dosyasında tutulur; uygulama yeniden başlatıldığında profiller korunur. Olmayan bir ID istenirse `/profiles/{id}` standart `application/problem+json` gövdesiyle 404, `/p/{id}` ise açıklayıcı bir 404 sayfası döner.
