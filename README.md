# NightShift

Steam indirmeleri bitince bilgisayarı kapatan veya uykuya alan küçük bir Windows uygulaması.

## Özellikler

- İnen oyun, yüzde, boyut ve tahmini kalan süre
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

## Notlar

- Yüzde ve kalan süre tahminidir.
- Kapatma işlemi, açık programları zorla kapattığı için işlerinizi önceden kaydedin.
- Valve veya Steam ile bir bağlantısı yoktur.

## Lisans

[MIT](LICENSE)
