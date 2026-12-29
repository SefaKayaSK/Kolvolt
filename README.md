# Kolvolt

**Türkçe** | [English](README.en.md)

PS4 kolunun şarjını gösteren ve onu Windows oyunlarına Xbox kolu olarak tanıtan küçük bir uygulama. Yan sanayi kollarla da çalışır.

**[Siteyi aç, kolu tarayıcında dene](https://sefakayask.github.io/Kolvolt/)**

![Kolvolt penceresi](docs/ekran.png)

![Tuş haritası](docs/tuslar.png)

## Özellikler

- **Şarj göstergesi:** Her kolun şarjını ayrı gösterir, %20'ye düşünce bildirim verir. Kollar şarjı %10'luk adımlarla bildirir.
- **Xbox kolu olarak tanıtma:** PS4 kolunu görmeyen oyunlar kolu Xbox 360 kolu olarak görür. Titreşim de çalışır.
- **Işık rengi:** Hazır renklerden ya da istediğin tondan seç. Her kolun rengi hatırlanır. İstersen ışık şarja göre yeşilden kırmızıya döner.
- **Canlı kol görseli:** Bastığın tuş, çubuklar ve dokunmatik yüzeydeki parmağın ekranda anında görünür.
- **Tuş haritası:** Görseldeki bir tuşa tıkla, istediğin Xbox tuşunu ver.
- **Çubuk kayması ayarı:** Kendi kendine yürüyen karakteri durdurur.
- **Dokunmatik yüzeyle fare:** İmleci oynat, dokunarak tıkla, iki parmakla kaydır. Tam ekran oyunda kendiliğinden kapanır.
- **Oyuna göre ayar:** Oyun öne gelince kendi tuş haritası ve ayarları devreye girer.
- **Boşta kapanma:** Bir süre dokunulmayan Bluetooth kolunu kapatır.
- **Güncelle butonu:** Yeni sürüm çıkınca haber verir, basınca indirip kurar.
- **Aynı anda 4 kola kadar**, Bluetooth veya USB ile.
- **Türkçe ve İngilizce:** Windows'un diliyle açılır, pencerenin altından değiştirilir.

## Gereksinimler

| Ne | Neden | Nereden |
| --- | --- | --- |
| Windows 10 veya 11 (64 bit) | | |
| .NET Framework 4.8 | Uygulamanın çalışması için | Windows 11'de hazır gelir |
| ViGEmBus sürücüsü | Yalnızca Xbox kolu özelliği için | [Resmi sayfa](https://github.com/nefarius/ViGEmBus/releases) |
| HidHide (isteğe bağlı) | "Çift basışı önle" ayarı için. Bu ayar deneysel, gerçek sürücüyle henüz denenmedi | [Resmi sayfa](https://github.com/nefarius/HidHide/releases) |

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

Bunlar varsayılanlar, hepsi **Tuşlar** sayfasından değişir.

| PS4 | Xbox |
| --- | --- |
| ✕ ○ □ △ | A B X Y |
| L1 R1 L2 R2 L3 R3 | LB RB LT RT LS RS |
| Share, dokunmatik yüzeye basma | Back |
| Options | Start |
| PS | Guide |

## Sorun giderme

- **Oyun bir basışı iki kez algılıyor:** Oyun PS4 kolunu da ayrıca görüyordur. HidHide'ı kur, **Genel > Çift basışı önle**'yi aç ve oyunu yeniden başlat. Kolvolt kapanınca HidHide'daki değişikliklerini geri alır.
- **Kolvolt beklenmedik şekilde kapandı ve kol hiçbir programda görünmüyor:** Kolvolt'u bir kez açıp kapat. Olmazsa HidHide'ın kendi uygulamasından kolun gizliliğini kaldır.
- **Oyuna özel ayar devreye girmiyor:** Eklediğin exe, oyunun başlatıcısı olabilir. Oyun açıkken **Oyun ekle** listesinden seç.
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

Kolvolt internete yalnızca yeni sürüm için bağlanır: açılınca ve günde bir kez bu GitHub sayfasına bakar, sen **Güncelle**'ye basarsan yeni sürümü buradan indirir. Seninle ya da kollarınla ilgili bir şey göndermez; GitHub, her sitede olduğu gibi IP adresini görür.

Ayarlarını, eklediğin oyunların adlarını ve kolların Bluetooth adreslerini exe'nin yanındaki `Kolvolt.ayar` dosyasında tutar. Bu dosyayı başkalarıyla paylaşma.

## Lisans

[MIT](LICENSE). Kolvolt bağımsız bir projedir; Sony, Microsoft veya Nefarius ile bağlantılı değildir ve onlar tarafından onaylanmamıştır. PlayStation, DualShock ve Xbox adları yalnızca uyumluluğu anlatmak için kullanılır ve kendi sahiplerinin markalarıdır.
