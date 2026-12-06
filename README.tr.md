# NightShift

Steam ve Epic Games indirmeleri bitince bilgisayarı kapatan veya uykuya alan küçük bir Windows uygulaması.

[English](README.md)

## İndirme

`NightShift.exe` dosyasını [son sürümden](https://github.com/EmirSungur/NightShift/releases/latest) indirin. Kurulum gerektirmez. Windows 10'da denendi; Windows 11'de de çalışması beklenir.

Exe henüz kod imzalı olmadığı için Windows SmartScreen ilk açılışta uyarı gösterebilir: **Daha fazla bilgi**'yi, ardından **Yine de çalıştır**'ı seçin.

## Nasıl kullanılır

1. Steam veya Epic Games Launcher'da bir indirme başlatın.
2. NightShift'i açın ve indirmeler bitince ne olacağını seçin: **Bilgisayarı kapat** veya **Uykuya al**.
3. Geri sayım süresini seçin: 1, 3 veya 5 dakika.
4. **Başlat**'a basın ve bilgisayarı kendi haline bırakın. Bir sınır da istiyorsanız önce **En geç saat**'i açıp saati ayarlayın.
5. Her şey bitince bir geri sayım penceresi açılır. İptal etmek için **Durdur**'a basın; hiçbir şey yapmazsanız bilgisayar kapanır veya uykuya geçer.

Dil (Türkçe, English, Deutsch, Русский) sağ üstteki düğmeden değiştirilir.

## Özellikler

- İnen oyunu yüzdesi ve boyutuyla, sırada bekleyen indirmeleri de gösterir
- Steam ve Epic Games indirmelerini birlikte izler
- İkisi de kuruluysa **Steam | Epic** sekmeleri her mağazanın indirmesini ve sırasını ayrı gösterir, ilerleme yüzdesi veya bekleyen indirme sayısıyla birlikte
- Duraklatılmış indirmeleri, ayrıca henüz bitmemiş olan doğrulama ve kurulum adımlarını tanır
- İptal edilebilen bir geri sayımdan sonra bilgisayarı kapatır veya uykuya alır
- İzlerken bilgisayarın kendiliğinden uyumasını engeller
- İsteğe bağlı en geç saat: indirmeler bitmese de o saatte işlemi yapar
- Son 10 kapatma, uyku ve hatanın geçmişini tutar (en alttaki **Geçmiş**)
- Bir indirme beklerken Steam veya Epic Games Launcher kapalıysa bunu söyler

## Bilmeniz gerekenler

- Kapatma işlemi açık programları zorla kapatır; işlerinizi önceden kaydedin.
- Geri sayım sürerken bilgisayar uyursa, saat değişirse veya uygulama donarsa, uyarısız işlem yapılmaz; geri sayım yeniden başlar.
- Yüzde, indirme sürerken tahmindir. Epic'te oyun klasörünün boyutundan hesaplanır; kurulu bir oyunu güncellerken yanıltıcı olabilir.
- Steam'in sıraya almadığı veya sonraya planladığı güncellemeler bekleyen indirme sayılmaz.
- En geç saat kapalıyken bilgisayar, NightShift'in gördüğü her indirme kurulduktan sonra kapatılır; işlem yapmadan hemen önce dosyalar son bir kez okunur. Artık görünmeyen bir indirme, iptal sayılmadan önce en çok 10 dakika beklenir.
- İzleme sürerken pencereyi kapatmak önce sorar, çünkü indirmeler bitince hiçbir şey yapılmaz.
- Aynı anda tek kopya çalışır; NightShift'i yeniden açmak ilk pencereyi öne getirir.
- Kapatma komutu başarısız olursa kırmızı bir mesajla bildirilir.
- En geç saat yalnızca NightShift izlerken geçerlidir. Saat gelince yine iptal edilebilen geri sayım açılır ve yeni indirmeler onu durdurmaz. Anahtar her açılışta kapalıdır.
- İndirme iptal edilirse izleme durur, en geç saat de düşer.

## Kaldırma

Kurulum yoktur. `NightShift.exe` dosyasını silmeniz yeterli. Ayarlar `%LOCALAPPDATA%\NightShift` klasöründe durur; isterseniz onu da silin.

## Güncelleme

NightShift güncelleme denetlemez, çünkü ağ kullanmaz. Güncellemek için yeni `NightShift.exe` dosyasını [son sürümden](https://github.com/EmirSungur/NightShift/releases/latest) indirin ve uygulama kapalıyken eskisinin yerine koyun. Ayarlarınız korunur.

## Sürümler

- **1.1.0**: Epic Games eklendi, Steam ve Epic ayrı sekmelerde görünür.
- **1.0.0**: Yalnızca Steam. [Sürümler sayfasında](https://github.com/EmirSungur/NightShift/releases) durur.

## Derleme

Windows ve .NET Framework 4 yeterlidir, ek bir şey indirmek gerekmez.

```powershell
powershell -ExecutionPolicy Bypass -File Source\Build.ps1
```

Bu komut `NightShift.exe` dosyasını üretir ve masaüstüne kısayol koyar. Sürümler, bu depodaki kaynak koddan GitHub Actions ile (`.github/workflows/build.yml`) derlenir.

## Gizlilik

NightShift ağ üzerinden hiçbir veri göndermez ve kullanıcı bilgisi toplamaz. Yalnızca bilgisayardaki Steam ve Epic Games Launcher kayıt ve günlük dosyalarını okur. Yalnızca `%LOCALAPPDATA%\NightShift` klasöründeki iki dosyayı yazar: `ayarlar.json` kapatma/uyku, geri sayım süresi, en geç saat ve dil seçiminizi, `gecmis.txt` son 10 kaydı tutar.

## Kod imzalama politikası

- Sürümleri yazan, inceleyen ve onaylayan kişi: Emir Sungur.
- Yayınlanan `NightShift.exe`, bu depodaki kaynak koddan derlenir.
- Program, kullanıcının açık onayı olmadan hiçbir şey yüklemez veya indirmez.

## Diğer başlatıcılar

Şu an yalnızca Steam ve Epic Games Launcher desteklenir. Başka bir başlatıcı (GOG Galaxy, EA App, Ubisoft Connect, ...) isterseniz lütfen [bir Issue açın](https://github.com/EmirSungur/NightShift/issues). Her başlatıcının önce gerçek bir indirmeyle denenmesi gerekir; yanlış bir tahmin bilgisayarı erken kapatabilir.

## Notlar

- NightShift'in Valve, Steam veya Epic Games ile bir bağlantısı yoktur.

## Lisans

[MIT](LICENSE)
