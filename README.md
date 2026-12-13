# Işık Kavanozları

Renkli ateş böceklerini kavanozlara sıralayarak karanlık bir bahçeyi aydınlattığın, süre baskısı olmayan rahatlatıcı bir mobil bulmaca oyunu. Bu repo, ilk 3 haftalık **"his" prototipidir**: amaç, dokunuşun, sesin ve ışığın iyi hissettirip hissettirmediğini 10 kişiyle test etmek.

Tasarım belgesi: [Işık Kavanozları: Oyun Tasarım Belgesi](https://claude.ai/artifact/1KLGPV4awWwSgUKWCeSMGL)

## Prototipte neler var

- Sıralama kuralları, geri alma ve "+ Kavanoz" yardımı
- Sonsuz bölüm üretici: her bölüm çözücüyle doğrulanır, oyuncu asla çözümsüz tabloya düşmez
- Tasarım belgesindeki zorluk eğrisi (3 renkten 10 renge, her 10 bölümde bir sakin "nefes" bölümü)
- Kavisli uçuş animasyonu, nefes alan ışık haleleri, kapak kapanışı, nazik "hayır" sallanması (kırmızı uyarı yok)
- Kodla sentezlenen sesler: her renk pentatonik bir nota, cam tınısı, kapak tıkı, gece ambiyansı
- Her renk ayrı bir yazlık meyve (çilek, portakal, üzüm, karpuz, limon, kiraz, kivi, şeftali, yaban mersini, armut); şekiller farklı olduğu için renk körü oyuncular da ayırt edebilir
- Beyaz arka plan, boyunlu ve vida dişli gerçekçi cam kavanozlar, metal kapak
- Bölüm sonunda böceklerin gökyüzüne yükselmesi; kazanılan ışıkla arka plandaki ateş böcekleri çoğalır
- Kavanozlar doldukça gökyüzünün kararması (gece döngüsü)
- Mobilde kavanoz tamamlanınca titreşim

Tüm görseller ve sesler kodla üretiliyor, yani hiçbir çizim ya da ses dosyası gerekmiyor. Gerçek çizim ve sesler geldiğinde `ProceduralArt` ve `SoundSynth` sınıflarının yerini alacaklar.

**Henüz yok (sonraki adımlar):** uykulu böcekler, rüzgâr esintisi, bahçe yerleşim ekranı, reklam ve satın alma, analitik, düzgün arayüz (şimdilik Unity'nin basit düğmeleri kullanılıyor).

## Nasıl açılır

1. [Unity Hub](https://unity.com/download) kur ve içinden bir **Unity 6** sürümü yükle. Android'de denemek istiyorsan kurarken "Android Build Support" modülünü de seç.
2. Bu repoyu bilgisayarına indir (GitHub'da **Code → Download ZIP** ya da `git clone`).
3. Unity Hub'da **Add → Add project from disk** ile indirdiğin klasörü seç. Sürüm sorarsa Unity 6'yı seç. İlk açılış birkaç dakika sürebilir.
4. Açılan sahnede üstteki **Play** düğmesine bas. Sahneye bir şey eklemen gerekmiyor, oyun kendini kurar.
5. Telefon gibi görmek için Game penceresinin üstündeki çözünürlük menüsünden dikey bir oran seç (ör. 1080x1920).

Telefonda denemek için: **File → Build Profiles → Android**, telefonu USB ile bağla (geliştirici modu ve USB hata ayıklama açık olmalı), **Build And Run**.

## Klasörler

| Klasör | İçerik |
| --- | --- |
| `Assets/Scripts/Core` | Oyun kuralları, çözücü, bölüm üretici. Unity'den bağımsız, test edilebilir saf C#. |
| `Assets/Scripts/Game` | Unity tarafı: kavanoz ve böcek görselleri, dokunma, ses, arayüz. |
| `Tests/CoreTests` | Kurallar ve ilk 150 bölüm için testler (Unity gerektirmez). |

## Testler

.NET 8 SDK kuruluysa:

```
dotnet run --project Tests/CoreTests
```

Şu anki sonuç: 767 kontrol geçiyor, ilk 150 bölüm yaklaşık 0,4 saniyede üretiliyor ve hepsi çözülebilir.

## Prototip testinde nelere bakmalı

- İlk 5 dakikada oyuncu kuralları açıklama olmadan anlıyor mu?
- Böcek konarken çıkan nota ve kapak sesi "bir daha yapayım" dedirtiyor mu?
- Oyuncu sıkıldı mı, gerildi mi, yoksa rahatladı mı? (Test sonrası 1 ile 5 arası puan iste.)
- Hangi bölümde bıraktı?
