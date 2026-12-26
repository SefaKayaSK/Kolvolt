# Kolvolt

PS4 kolunun şarjını gösteren ve onu Windows oyunlarına Xbox kolu olarak tanıtan küçük bir uygulama. Yan sanayi kollarla da çalışır.

*A small Windows app that shows your PS4 controller's battery and presents it to games as an Xbox 360 controller. The interface is in Turkish.*

![Kolvolt penceresi](docs/ekran.png)

## Özellikler

- **Şarj göstergesi:** Her kolun şarjını ayrı gösterir, %20'ye düşünce bildirim verir. Kollar şarjı %10'luk adımlarla bildirir.
- **Xbox kolu olarak tanıtma:** PS4 kolunu görmeyen oyunlar kolu Xbox 360 kolu olarak görür. Titreşim de çalışır.
- **Işık rengi:** Hazır renklerden ya da istediğin tondan seç. Her kolun rengi hatırlanır.
- **Aynı anda 4 kola kadar**, Bluetooth veya USB ile.

## Gereksinimler

| Ne | Neden | Nereden |
| --- | --- | --- |
| Windows 10 veya 11 (64 bit) | | |
| .NET Framework 4.8 | Uygulamanın çalışması için | Windows 11'de hazır gelir |
| ViGEmBus sürücüsü | Yalnızca Xbox kolu özelliği için | [Resmi sayfa](https://github.com/nefarius/ViGEmBus/releases) |
| HidHide (isteğe bağlı) | Oyun bir basışı iki kez algılarsa | [Resmi sayfa](https://github.com/nefarius/HidHide/releases) |

ViGEmBus kurulu değilse Kolvolt bunu söyler ve indirme sayfasını açan bir düğme gösterir. Şarj ve ışık rengi sürücü olmadan da çalışır. ViGEmBus'ın geliştirilmesi durduruldu, ama son sürümü (1.22.0) indirilebilir durumda. Eski sürümlerin güncelleyicisi artık başkasına ait bir adrese bağlandığı için [geliştiricisi güncellemeyi ya da ayarını değiştirmeyi öneriyor](https://docs.nefarius.at/projects/ViGEm/End-of-Life/).

## Kullanım

1. ViGEmBus'ı kur.
2. **Releases** bölümünden `Kolvolt.exe` dosyasını indirip çalıştır. Kurulum gerekmez.
3. Kolu Bluetooth ya da USB ile bağla.
4. Oyunu Kolvolt açıldıktan sonra başlat ve oynarken Kolvolt'u açık bırak.

Windows ilk açılışta uyarı gösterirse aşağıdaki [Windows uyarısı](#windows-uyarısı) bölümüne bak.

### Windows uyarısı

İlk açılışta "Windows kişisel bilgisayarınızı korudu" penceresi çıkabilir. Bu, virüs bulunduğu anlamına gelmez. Exe'nin henüz ücretli bir imzası yok ve az kişi indirdiği için Windows onu tanımıyor.

Dosyayı çalıştırmadan önce kendin kontrol edebilirsin:

- **Yalnızca bu sayfanın Releases bölümünden indir.** Başka sitelerdeki kopyalara güvenme.
- **Parmak izini karşılaştır.** PowerShell'de aşağıdaki komutun sonucu, sürüm notundaki SHA-256 ile aynı olmalı:

  ```powershell
  Get-FileHash .\Kolvolt.exe
  ```

- **Nereden geldiğini doğrula.** 1.0.1 ve sonrasını GitHub bu koddan derler ve imzalı bir kayıt bırakır. [GitHub CLI](https://cli.github.com) ile bakabilirsin:

  ```powershell
  gh attestation verify .\Kolvolt.exe --repo SefaKayaSK/Kolvolt
  ```

- **Ya da kendin derle.** Tek komut yeter, [Derleme](#derleme) bölümüne bak.

Kontrol ettikten sonra açmak istersen **Ek bilgi** > **Yine de çalıştır**'ı seç. SmartScreen'i kapatmana gerek yok.

### Çevrim içi oyunlarda dikkat

Bazı hile koruma sistemleri sanal kolları engeller. DS4Windows gibi benzer programlar açıkken bazı oyunların başlamadığı bildirildi, hesap cezası riski de olabilir. Kolvolt'u tek oyunculu oyunlar için kullanman önerilir. Rekabetçi çevrim içi oyunlardan önce kapat ve oyunun kurallarına bak.

### Tuş karşılıkları

| PS4 | Xbox |
| --- | --- |
| ✕ ○ □ △ | A B X Y |
| L1 R1 L2 R2 L3 R3 | LB RB LT RT LS RS |
| Share, dokunmatik yüzeye basma | Back |
| Options | Start |
| PS | Guide |

## Sorun giderme

- **Oyun bir basışı iki kez algılıyor:** Oyun PS4 kolunu da ayrıca görüyordur. HidHide ile PS4 kolunu gizle ve Kolvolt'u izin verilenlere ekle.
- **Şarj hep aynı kalıyor:** Bazı yan sanayi kollar şarjı doğru bildirmez. Kolvolt kolun söylediğini gösterir.
- **Kol başka bir programda garip davranıyor:** Kolvolt, Bluetooth kolunu ayrıntılı veri moduna geçirir. Kolu kapatıp açınca eski haline döner.

## Derleme

Ek kurulum gerekmez, Windows'un içindeki derleyici kullanılır:

```bat
derle.cmd
```

Testler için ViGEmBus kurulu olmalı:

```bat
test\derle-test.cmd
test\Test.exe
```

Sürücü yoksa `test\Test.exe protokol` yalnızca sürücü istemeyen testleri çalıştırır.

`test\Zincir.exe`, Kolvolt açıkken sahte PS4 kolları takıp bütün yolu dener. `test\Zorla.exe` ise Kolvolt kapalıyken çalıştırılır.

## Gizlilik

Kolvolt internete bağlanmaz. Seçtiğin renkleri, kolun Bluetooth adresiyle birlikte exe'nin yanındaki `Kolvolt.ayar` dosyasında tutar. Bu dosyayı başkalarıyla paylaşma.

## Lisans

[MIT](LICENSE). Kolvolt bağımsız bir projedir; Sony, Microsoft veya Nefarius ile bağlantılı değildir ve onlar tarafından onaylanmamıştır. PlayStation, DualShock ve Xbox adları yalnızca uyumluluğu anlatmak için kullanılır ve kendi sahiplerinin markalarıdır.
