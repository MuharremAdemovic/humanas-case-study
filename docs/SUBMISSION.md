# Submission write-up

**Repo:** https://github.com/MuharremAdemovic/humanas-case-study
**Stack:** C# / .NET 10, ASP.NET Core Minimal API

## 1. The gaps you filled in

### Required vs. optional fields

Üçü de (`name`, `headline`, `skills`) zorunlu; opsiyonel alan koymadım.

Gerekçe: bu profilin tek amacı **paylaşılmak**. Headline'ı veya skill'i olmayan bir profil, paylaşıldığında karşı tarafa hiçbir şey söylemeyen boş bir link demek. "Eksik veriyle de kaydedelim, sonra doldurur" yaklaşımı, bir güncelleme yolu olmadığı için (aşağıya bakınız) burada kalıcı olarak boş profiller üretirdi.

Detaylar:

- Validation **tüm hataları birden** döner, ilk hatada durmaz — kullanıcı üç kez deneme yapmasın. Hatalar alan bazında (`{"name": ["..."], "skills": ["..."]}`) döner, istemci hangi alanın reddedildiğini metinden ayrıştırmak zorunda kalmasın.
- `name` ve `headline` trim'lenir; `skills` içindeki boş/whitespace elemanlar atılır ve **tekrarlar elenir** (`["C#", "c#"]` → `["C#"]`). Aynı skill'i iki kez yazmak veri değil yazım hatası; profilde iki rozet olarak göstermenin anlamı yok.
- **Uzunluk sınırları var**: name ≤ 80, headline ≤ 160, en fazla 25 skill, her biri ≤ 40 karakter. Sınır yokken tek bir istek 100.000 karakterlik bir isimle hem diski hem de paylaşılan sayfayı şişirebiliyordu — kimliği olmayan, herkese açık bir `POST` için bu asıl maliyet kalemi.
- `skills: [""]` özellikle reddedilir. Store bu elemanları filtrelediği için, sadece "liste boş değil" kontrolü profili sıfır skill'le kaydettirirdi — yani validation'ın verdiği garanti sessizce bozulurdu.
- Validation `CreateProfileRequest` üzerinde yaşıyor, ama **store da kendisi çağırıyor**. Store, çağıranın doğrulama yaptığına güvenmiyor: içerideki `request.Name!` gibi null-forgiving ifadeler ancak bu guard varsa gerçekten güvenli. Yarın biri endpoint dışından store'u çağırdığında sessiz bir `NullReferenceException` yerine net bir hata alsın istedim.

### Hata sözleşmesi: her şey `problem+json`

Validation 400'ü, bozuk gövde 400'ü, 404, 405, 415 ve beklenmedik 500 — hepsi aynı gövde şeklini döner (RFC 9457).

Buna ayrıca dikkat etmemin sebebi: ASP.NET'in varsayılan davranışı **ortama göre değişiyordu**. Gövdesi bozuk bir istek (`{bad}`, boş gövde, `"name": 123`) Development'ta stack trace içeren bir HTML sayfası, Production'da ise **gövdesiz** bir 400 üretiyordu. Yani aynı endpoint, aynı hatada üç farklı biçim döndürüyordu ve istemcinin yazacağı hata işleme kodu sunucunun ortamına bağlı hale geliyordu. `ThrowOnBadRequest`'i her ortamda açıp tek bir `IExceptionHandler` ile normalize ettim; hata detayı loglara gidiyor, yanıt gövdesine değil.

### Paylaşılan sayfa arama motorlarına kapalı

`/p/{id}` hem `<meta name="robots" content="noindex, nofollow">` hem de `X-Robots-Tag` header'ı döner.

Bu, ID kararının doğrudan devamı: erişim kontrolüm "linki tahmin edemezsin" varsayımına dayanıyor. Bir arama motoru linkleri indekslerse profiller aranabilir hale gelir ve tahmin edilemezliğin hiçbir önemi kalmaz — güvenliği ID'nin entropisi değil, linki kimin gördüğü belirlerdi.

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

Listedeki diğer işler (gerçek veritabanı, arama, sayfalama) sonradan sancısız eklenebiliyor — hiçbiri mevcut veriyi kalıcı olarak sakat bırakmıyor. Bu yüzden sıralamada öne aldım.

Hemen ardından gelecek: `POST /profiles` için rate limiting. Alan uzunluklarını sınırladım ama istek **sayısı** hâlâ sınırsız; kimlik doğrulaması olmayan bir yazma endpoint'inde tek bir istemci hâlâ diski doldurabilir. Bunu ikinci sıraya koymamın sebebi, revoke'un aksine geriye dönük olarak eklenebilmesi — bugün eklenmemesi dünkü verinin değerini düşürmüyor.

Daha sonrası: profil sayısı büyüdüğünde JSON dosyası (tamamı bellekte + her yazmada tam dosyayı yeniden yazma) sınırına dayanır. `IProfileStore` arkasında SQLite'a geçmek tek sınıflık bir iş — bu yüzden bugün yapmadım.

### Testler

"Full test suite" kapsam dışı, o yüzden kapsam peşinde koşmadım: tek dosyada 11 test var (`tests/ProfileLink.Tests`, `dotnet test src/ProfileLink.sln` ile çalışır). Integration test, mock, CI, coverage eşiği yok — hepsi saf unit test ve toplam 80 ms sürüyor.

Seçim kriterim şuydu: **elle test ederken tetiklenmeyen, ama bozulduğunda sessizce zarar veren** yollar. Her satırı test etmenin buradaki getirisi düşük; asıl risk gözle görülmeyen yerlerde.

- **Eşzamanlılık** — 50 paralel `Create`'te ID çakışmaması ve hiçbirinin kaybolmaması. Swagger'dan tek tek denerken bu hata asla ortaya çıkmaz.
- **Bozuk dosyadan kurtarma** — geçersiz JSON yedeğe alınıp uygulama açılıyor mu; şekli bozuk (`"skills": null`) kayıtlar atlanıyor mu.
- **Kalıcılık** — yeni bir instance eski profili okuyabiliyor mu. Tüm "paylaşılabilir link" iddiası buna dayanıyor.
- **İki gerçek regresyon** — `skills: [""]` kabulü ve `<title>`'ın çift encode edilmesi. İkisi de bir kez gözden kaçtı; test yazmanın en net gerekçesi bu.
- **XSS encode'u** ve alan uzunluğu sınırları.

Yazmadıklarım da bilinçli: her alan için ayrı sınır-değeri testi, ID alfabesinin doğruluğu (bir sabiti test etmek), endpoint'lerin HTTP seviyesinde testi. Bunlar kapsam sayısını artırırdı ama gerçek bir risk kapatmıyordu.

## 3. AI tools

Evet — Claude Code kullandım.

**Kendim yaptığım kısım:** veri modeli, store'un tasarımı ve yukarıdaki üç kararın hepsi (dosyaya persist etme, her seferinde yeni ID, ID alfabesi ve uzunluğu). Bunların gerekçelerini kod içine yorum olarak da yazdım.

**AI'a yaptırdığım kısım:** kodun hata taraması, endpoint katmanı, HTML görünüm, testler ve Swagger entegrasyonu. Tarama işe yaradı — projenin o an **derlenmediğini** (eksik `using`), `.sln` dosyasının configuration blokları boş olduğu için `dotnet build`'in hiçbir şey derlemeden "başarılı" dediğini, ve `skills: [""]` validation açığını bu turda yakaladık.

İkinci bir gözden geçirme turunda ise şunlar çıktı ve düzeltildi: bozuk gövdenin ortama göre üç farklı hata biçimi döndürmesi, alan uzunluğu sınırının hiç olmaması (100.000 karakterlik bir isim 201 alıyordu), elle düzenlenmiş/eski bir `profiles.json` içindeki `"skills": null` gibi bir kaydın okuma anında `NullReferenceException` üretmesi, ve tarihin sunucunun locale'ine göre basılması (aynı link Türkçe sunucuda "Ağu", İngilizce sunucuda "Aug" gösteriyordu).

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

Testler için (repo kökünden):

```bash
dotnet test src/ProfileLink.sln
```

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

Veri `src/profiles.json` dosyasında tutulur; uygulama yeniden başlatıldığında profiller korunur. Olmayan bir ID istenirse `/profiles/{id}` standart `application/problem+json` gövdesiyle 404, `/p/{id}` ise açıklayıcı bir 404 sayfası döner — tarayıcıya JSON göstermenin anlamı yok.

Dosya `.gitignore`'da: çalışma anında oluşan lokal veri, kaynak kod değil. Repo'yu klonlayan biri boş bir dosyayla başlar.
