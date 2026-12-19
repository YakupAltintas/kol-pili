# Kol Pili 🎮🔋

Oyun kollarınızın, farenizin, klavyenizin, kulaklığınızın ve bilgisayarınızın pil durumunu Windows görev çubuğunda (sistem tepsisinde) gösteren küçük bir uygulama.
Kurulum gerektirmez, tek bir `.exe` dosyasıdır.

![Kollar sayfası](docs/kollar.png)

## Özellikler

- **Tepside canlı pil yüzdesi:** Simge, pili en düşük olan cihazın (ya da sizin seçtiğiniz cihazın) yüzdesini gösterir ve renk değiştirir:
  🟢 %50'nin üstü, 🟠 %21–50, 🔴 %20 ve altı. Kol şarj olurken simgenin altında beyaz bir çizgi çıkar.

  ![Tepsi simgeleri](docs/simgeler.png)

- **Ana pencere:** Her cihaz için büyük pil göstergesi, cihaz türü, bağlantı türü (USB / Bluetooth / kablosuz alıcı), şarj durumu,
  son 2 saatin pil grafiği ve tahmini kalan süre.
- **Hızlı bakış:** Tepsi simgesine tek tıklayınca küçük bir pencere açılır.

  ![Hızlı bakış](docs/hizli-bakis.png)

- **Düşük pil bildirimi:** Pil belirlediğiniz eşiğin altına inince Windows bildirimi gelir.
- **Arka planda sessiz çalışma:** Program açılınca pencere göstermez, sadece tepside durur. Ana pencere siz isteyene kadar açılmaz.
- **Cihaz takılınca uyanır:** Bağlı cihaz yokken hiçbir şey okumaz, beklemede kalır. Windows bir cihaz takıldığını
  (USB, Bluetooth ya da kablosuz alıcı) bildirince uyanır, cihaz çıkarılınca yeniden beklemeye geçer. Dizüstü pili değişince Windows'un güç bildirimiyle güncellenir.
- **Düşük bellek kullanımı:** Pencereler yalnızca açıkken bellekte tutulur, kapatılınca tamamen atılır.
  Tepside dururken yaklaşık 5–7 MB bellek kullanır.
- **Gösterilecek cihazları seçme:** Ayarlar sayfasında her cihazı açıp kapatabilirsiniz. Kapattığınız cihazlar listelerde,
  tepside ve bildirimlerde görünmez. Tepsi simgesinde hangi cihazın görüneceğini de seçebilirsiniz.
- **Ayarlar:** Yenileme aralığı, uyarı eşiği, bildirimler, Windows ile başlatma ve kapatınca tepside kalma.

  ![Ayarlar](docs/ayarlar.png)

## Desteklenen cihazlar

| Cihaz | USB | Bluetooth | Pil bilgisi |
|---|---|---|---|
| PlayStation 4 DualShock 4 (v1 / v2) | ✅ | ✅ | Yüzde (%10'luk adımlarla) |
| PlayStation 5 DualSense | ✅ | ✅ | Yüzde (%10'luk adımlarla) |
| PlayStation 5 DualSense Edge | ✅ | ✅ | Yüzde (%10'luk adımlarla) |
| Xbox kolları (XInput) | ✅ | ✅ | Seviye: Boş / Düşük / Orta / Dolu |
| MSI kablosuz fareler (Clutch GM51 Wireless; GM31, Versa 300 Elite de olabilir) | ✅ kablosuz alıcı | – | Yüzde |
| Pil bildiren Bluetooth cihazlar (fare, klavye, kulaklık…) | – | ✅ | Yüzde (Windows Ayarlar'daki değer) |
| Pilini standart HID alanında bildiren kablosuz alıcılı cihazlar | ✅ | – | Yüzde |
| Bu bilgisayar (dizüstü pili) | – | – | Yüzde, şarj durumu, kalan süre |

Xbox kolları Windows'a yüzde değil, yalnızca seviye bildirir; uygulama da bunu olduğu gibi gösterir.

Logitech, Razer gibi markaların kendine özel protokol kullanan fareleri henüz desteklenmiyor; bunlar Bluetooth ile
bağlıysa Windows'un pil bilgisi üzerinden görünürler.

## İndirme ve çalıştırma

1. [Releases](../../releases) sayfasından en güncel `KolPili.exe` dosyasını indirin.
2. Dosyayı kalıcı bir klasöre koyun (ör. `Belgeler\KolPili`) ve çift tıklayın.

Windows SmartScreen "tanınmayan uygulama" uyarısı verebilir; *Ek bilgi → Yine de çalıştır* ile açabilirsiniz.
Uygulama yalnızca Windows'ta hazır gelen .NET Framework 4.x'e ihtiyaç duyar (Windows 10 ve 11'de vardır).

### Kullanım

| İşlem | Sonuç |
|---|---|
| EXE'ye çift tıklama | Uygulama arka planda, tepside başlar (pencere açılmaz) |
| Uygulama açıkken EXE'ye tekrar tıklama | Yeni kopya açılmaz, "zaten çalışıyor" bildirimi gelir |
| Tepsi simgesine tek tıklama | Hızlı bakış penceresi |
| Tepsi simgesine çift tıklama | Ana pencere |
| Tepsi simgesine sağ tıklama | Menü: Ana pencereyi aç, Hızlı bakış, Şimdi yenile, Çıkış |
| Ana pencereyi kapatma | Uygulama tepside çalışmaya devam eder (ayarlardan değiştirilebilir) |

> **İpucu:** Windows 11 yeni tepsi simgelerini `^` okunun altına gizler. Simgenin hep görünmesi için
> onu görev çubuğuna sürükleyin ya da *Ayarlar → Kişiselleştirme → Görev çubuğu → Diğer sistem tepsisi simgeleri*
> bölümünden **Kol Pili**'yi açın.

## Sık karşılaşılan sorunlar

### Kol görünüyor ama "HidHide gizliyor" yazıyor

DS4Windows gibi araçlarla birlikte kurulan **HidHide**, kolu izin verilmemiş programlardan gizler.
Çözüm: *HidHide Configuration Client* uygulamasını açın, **Applications** sekmesinde **+** ile `KolPili.exe`'yi ekleyin.
Ya da komut satırından:

```powershell
& "C:\Program Files\Nefarius Software Solutions\HidHide\x64\HidHideCLI.exe" --app-reg "C:\Tam\Yol\KolPili.exe"
```

HidHide izni dosyanın tam yoluna bağlıdır; EXE'yi başka bir klasöre taşırsanız yeniden eklemeniz gerekir.

### Bluetooth kolda pil "?" görünüyor

Kol yeni bağlandıysa birkaç saniye bekleyin ya da sağ tık menüsünden **Şimdi yenile**'yi seçin.

## Kaynaktan derleme

Ek bir SDK gerekmez; Windows'taki .NET Framework derleyicisi yeterlidir:

```powershell
.\build.ps1
```

Komut, aynı klasörde `KolPili.exe` dosyasını üretir.

Test için, bulunan cihazları bir dosyaya yazıp çıkan bir mod da vardır:

```powershell
.\KolPili.exe --dump sonuc.txt
```

## Nasıl çalışır?

- **PlayStation kolları:** HID arayüzü üzerinden kolun giriş raporu okunur. Pil bilgisi DualShock 4'te
  USB raporunun 30. baytında (Bluetooth'ta 32.), DualSense'te 53. baytında (Bluetooth'ta 54.) bulunur.
  Bluetooth'ta kol, bir özellik (feature) raporu okunana kadar pil bilgisi içermeyen kısa rapor gönderir;
  uygulama bu raporu okuyarak tam rapor moduna geçirir.
- **Xbox kolları:** `xinput1_4.dll` içindeki `XInputGetBatteryInformation` kullanılır.
- **Bluetooth cihazlar:** Windows'un Bluetooth sayfasında gösterdiği pil yüzdesi, cihaz özelliği `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`
  üzerinden okunur. Eşleşmiş ama bağlı olmayan cihazlar gösterilmez.
- **MSI fareler:** MSI'ın kendi HID kanalına (`FF0D`) yalnızca durum okuyan bir sorgu gönderilir: kablosuz alıcıda `52 97`,
  kabloda `0F 20`. Cevaptaki pil baytının en üst biti şarj durumu, kalanı yüzdedir. Sorgu dakikada en fazla bir kez gönderilir.
- **Standart HID pil alanı:** Usage Page `0x06` / Usage `0x20` (Battery Strength) bildiren cihazlar okunur.
- **Dizüstü pili:** `GetSystemPowerStatus`.
- **Uyanma:** `RegisterDeviceNotification` ile tüm cihaz takılma/çıkarılma bildirimleri dinlenir.
  Düzenli okuma yalnızca en az bir dış cihaz bağlıyken çalışır.
- **Bellek:** Pencereler kapatılınca bellekten atılır; ardından ve tepside beklerken yaklaşık 5 dakikada bir
  çöp toplayıcı çalıştırılıp çalışma kümesi (`SetProcessWorkingSetSize`) küçültülür. Pil geçmişi, değer değişmediği
  sürece dakikada en fazla bir kayıtla tutulur.
- **Ayarlar** `HKCU\Software\KolPili` altında, "Windows ile başlat" ise
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` altında tutulur.

## Lisans

MIT
