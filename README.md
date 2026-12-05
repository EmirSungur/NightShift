# NightShift

Steam indirmeleri bitince bilgisayarı kapatan veya uykuya alan küçük bir Windows uygulaması.

## Özellikler

- İnen oyun, yüzde ve boyut
- Sıradaki indirmeler
- İndirme bitince kapatma veya uyku
- Durdurulabilen geri sayım (1, 3 veya 5 dakika)

Steam hesabına bağlanmaz. Yalnızca bilgisayardaki Steam kayıt ve günlük dosyalarını okur.

## Derleme

Windows ve .NET Framework 4 yeterlidir, ek bir şey indirmek gerekmez.

```powershell
powershell -ExecutionPolicy Bypass -File Source\Build.ps1
```

Bu komut `NightShift.exe` dosyasını üretir ve masaüstüne kısayol koyar.

Sürümler, bu depodaki kaynak koddan GitHub Actions ile (`.github/workflows/build.yml`) otomatik derlenebilir.

## Gizlilik

NightShift ağ üzerinden hiçbir veri göndermez ve kullanıcı bilgisi toplamaz. Yalnızca bilgisayardaki Steam kayıt ve günlük dosyalarını okur. Tek yazdığı dosya, kapatma/uyku ve geri sayım seçimini tuttuğu `%LOCALAPPDATA%\NightShift\ayarlar.json` dosyasıdır.

## Code signing policy

- Kodu yazan, inceleyen ve sürümleri onaylayan kişi: Emir Sungur.
- Yayınlanan `NightShift.exe`, bu depodaki kaynak koddan derlenir.
- Program, kullanıcının açık onayı olmadan hiçbir şey yüklemez veya indirmez.

## Notlar

- Yüzde, indirme sürerken tahminidir.
- Kapatma işlemi, açık programları zorla kapattığı için işlerinizi önceden kaydedin.
- Valve veya Steam ile bir bağlantısı yoktur.

## Lisans

[MIT](LICENSE)
