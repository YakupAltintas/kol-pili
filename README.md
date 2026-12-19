# Kol Pili 🎮🔋

Oyun kollarınızın pil durumunu Windows görev çubuğunda (sistem tepsisinde) gösteren küçük bir uygulama.
Kurulum gerektirmez, tek bir `.exe` dosyasıdır.

![Kollar sayfası](docs/kollar.png)

## Özellikler

- **Tepside canlı pil yüzdesi:** Simge, pili en düşük olan kolun yüzdesini gösterir ve renk değiştirir:
  🟢 %50'nin üstü, 🟠 %21–50, 🔴 %20 ve altı. Kol şarj olurken simgenin altında beyaz bir çizgi çıkar.

  ![Tepsi simgeleri](docs/simgeler.png)

- **Ana pencere:** Her kol için büyük pil göstergesi, bağlantı türü (USB / Bluetooth), şarj durumu,
  son 2 saatin pil grafiği ve tahmini kalan süre.
- **Hızlı bakış:** Tepsi simgesine tek tıklayınca küçük bir pencere açılır.

  ![Hızlı bakış](docs/hizli-bakis.png)

- **Düşük pil bildirimi:** Pil belirlediğiniz eşiğin altına inince Windows bildirimi gelir.
- **Arka planda sessiz çalışma:** Program açılınca pencere göstermez, sadece tepside durur. Ana pencere siz isteyene kadar açılmaz.
- **Kol takılınca uyanır:** Bağlı kol yokken hiçbir şey okumaz, beklemede kalır. Windows bir kol takıldığını
  (USB ya da Bluetooth) bildirince uyanır, kol çıkarılınca yeniden beklemeye geçer.
- **Düşük bellek kullanımı:** Pencereler yalnızca açıkken bellekte tutulur, kapatılınca tamamen atılır.
  Tepside dururken yaklaşık 5–7 MB bellek kullanır.
- **Ayarlar:** Yenileme aralığı, uyarı eşiği, bildirimler, Windows ile başlatma ve kapatınca tepside kalma.

  ![Ayarlar](docs/ayarlar.png)

## Desteklenen kollar

| Kol | USB | Bluetooth | Pil bilgisi |
|---|---|---|---|
| PlayStation 4 DualShock 4 (v1 / v2) | ✅ | ✅ | Yüzde (%10'luk adımlarla) |
| PlayStation 5 DualSense | ✅ | ✅ | Yüzde (%10'luk adımlarla) |
| PlayStation 5 DualSense Edge | ✅ | ✅ | Yüzde (%10'luk adımlarla) |
| Xbox kolları (XInput) | ✅ | ✅ | Seviye: Boş / Düşük / Orta / Dolu |

Xbox kolları Windows'a yüzde değil, yalnızca seviye bildirir; uygulama da bunu olduğu gibi gösterir.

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

Test için, bulunan kolları bir dosyaya yazıp çıkan bir mod da vardır:

```powershell
.\KolPili.exe --dump sonuc.txt
```

## Nasıl çalışır?

- **PlayStation kolları:** HID arayüzü üzerinden kolun giriş raporu okunur. Pil bilgisi DualShock 4'te
  USB raporunun 30. baytında (Bluetooth'ta 32.), DualSense'te 53. baytında (Bluetooth'ta 54.) bulunur.
  Bluetooth'ta kol, bir özellik (feature) raporu okunana kadar pil bilgisi içermeyen kısa rapor gönderir;
  uygulama bu raporu okuyarak tam rapor moduna geçirir.
- **Xbox kolları:** `xinput1_4.dll` içindeki `XInputGetBatteryInformation` kullanılır.
- **Uyanma:** `RegisterDeviceNotification` ile HID ve Xbox (XUSB) cihaz takılma/çıkarılma bildirimleri dinlenir.
  Düzenli okuma yalnızca en az bir kol bağlıyken çalışır.
- **Bellek:** Pencereler kapatılınca bellekten atılır; ardından ve tepside beklerken yaklaşık 5 dakikada bir
  çöp toplayıcı çalıştırılıp çalışma kümesi (`SetProcessWorkingSetSize`) küçültülür. Pil geçmişi, değer değişmediği
  sürece dakikada en fazla bir kayıtla tutulur.
- **Ayarlar** `HKCU\Software\KolPili` altında, "Windows ile başlat" ise
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` altında tutulur.

## Lisans

MIT
