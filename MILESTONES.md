# Hareket Gücü — Rehab Dönüşümü Milestone Planı

**Oluşturma:** 2026-06-11
**Amaç:** Oyunu "refleks testi"nden gerçek rehabilitasyon egzersizlerine dayalı,
cezasız ve motive edici bir exergame'e dönüştürmek. Aşırı profesyonellik hedeflenmiyor;
gerçek egzersiz temeli + rubrik puanlarını toplamak yeterli.

**Çalışma şekli:** Milestone'lar sırayla, teker teker işlenir. Her milestone'un
"Bitti sayılır" listesi tamamlanmadan sonrakine geçilmez.

---

## Dayandığı gerçek rehabilitasyon egzersizleri

| Oyundaki hareket | Gerçek egzersiz | Hedef bölge |
|---|---|---|
| Sağ/Sol kolu yana kaldırma | Omuz abdüksiyonu | Omuz (deltoid, supraspinatus) |
| İki kolu yukarı kaldırma | Bilateral omuz fleksiyonu/elevasyonu | Omuz kuşağı |
| Gövdeyi sağa/sola eğme | Lateral gövde fleksiyonu | Gövde yan fleksörleri (QL, oblikler) |

## Rehber ilkeler (her milestone'da geçerli)

1. **Akış asla durmaz** — başarısızlık cezasızdır, kaçan tekrar sessizce geçer.
2. **Toplama çerçevesi** — hareket bir şey *kazandırır*, kaçırmak bir şey *kaybettirmez*.
3. **Eşik hastaya uyar** — kalibrasyonda ölçülen kişisel ROM'un ~%75'i hedeftir.
4. **Kısmi efor görünürdür** — eşiğin altındaki hareket de ekranda karşılık bulur.
5. **Set–dinlenme ritmi** — gerçek fizyoterapi seansı gibi: set, mola, set.

## Rubrik eşlemesi (toplam 100 + bonus)

| Rubrik kalemi | Puan | Karşılayan milestone |
|---|---|---|
| Özgünlük + planlama | 5 | M1 (rehab konsepti) + bu dosya |
| Oyun mekanikleri | 5 | M1, M2 |
| Kodlama kalitesi (SOLID, modüler) | 15 | Tüm M'ler + M6 gözden geçirme |
| Nesne kullanımı (Prefab/Component) | 5 | M1 (toplanabilir prefab'ları) |
| Fizik ve çarpışma (Rigidbody/Collider/Raycast) | 5 | M1 (trigger toplama), M4 |
| UI / UX | 5 | M1 (ROM çubuğu), M3, M5 |
| 3D sahne + grafik + **ses/müzik** | 10 | M4 |
| **Animasyon (Animator, Blend Tree)** | 10 | M4 |
| Optimizasyon | 5 | M6 |
| Oynanabilirlik + hata yönetimi | 5 | M1, M6 |
| Sunum | 25 | M6 (anlatım dokümanı + prova) |
| Dokümantasyon | 5 | M6 |
| **Bonus: exergame** | + | Zaten var (webcam) |
| **Bonus: kayıt sistemi** | + | M5 |

---

## M1 — Cezasız akış + toplama mekaniği (ÇEKİRDEK DÖNÜŞÜM)

**Rehab ilkesi:** Hatasız öğrenme; kaçınma değil ödül çerçevesi.
**Sorun:** Karakter engelde durup tekrarı sonsuza dek bekliyor — "yapamadın" baskısı.

### Yapılacaklar
- [x] `PlayerController` / `CourseManager`: karakter **hiç durmaz**; engele yaklaşınca
      hafif yavaşlama (approachSpeed 1.5 → 3.5) ama bekleme kaldırıldı.
- [x] Engeller **toplanabilir kürelere** dönüştü: doğru hareket pencere içinde yapılırsa
      altın küre oyuncuya uçar; kaçırılırsa sessizce söner, ceza yok.
      Toplama penceresi: kapıdaki BoxCollider trigger (birincil) + mesafe güvenlik ağı.
- [x] `Assets/Resources/CollectibleOrb.prefab` (emissive altın küre + halka) oluşturuldu.
- [x] HUD'a **ROM dolum çubukları** (`RomBarUI.cs`): iki kol için canlı açı, hedef
      çizgisi, gri→sarı→yeşil renk geçişi. Kamera yoksa otomatik gizlenir.
- [x] "Toplanan: X" pozitif sayaç; ilerleme çubuğu artık parkur konumunu gösteriyor
      (toplamadan bağımsız hep ilerler). Kaçırılan hiçbir yerde görünmüyor.
- [x] Seans parkur bitince tamamlanır (`OnCourseFinished`); 15/15 şartı kalktı.

### Bitti sayılır
- [x] Karakter baştan sona hiç durmadan koşuyor. *(doğrulandı: girdisiz tam tur, z=0→245)*
- [x] Doğru hareket → küre toplanıyor, pozitif geri bildirim geliyor. *(doğrulandı: canlı testte 3 toplama)*
- [x] Hiçbir hareket yapılmasa bile oyun sonuna akıyor ve sonuç ekranı geliyor.
      *(doğrulandı: SeansTamamlandi yüklendi, süre/rep aktarımı çalıştı)*
- [x] ROM çubuğu webcam'de kol açısını canlı gösteriyor. *(ekran görüntüsüyle doğrulandı)*
- [x] Klavye fallback aynen çalışıyor. *(aynı InputRouter olayları — trigger testiyle doğrulandı;
      elle tam tur kullanıcı tarafından oynanacak)*

**Durum: ✅ TAMAMLANDI (2026-06-11).** Not: Kaçırılan kapının duvarı yerinde kalıyor ve
oyuncu içinden geçiyor (collider'lar bilinçli kaldırıldı) — görsel cila M4'te ele alınabilir.

---

## M2 — Kişisel ROM kalibrasyonu + uyarlanabilir eşik

**Rehab ilkesi:** Eşik hastaya göre şekillenir (shaping); hedef ~%80 başarı oranı.

### Yapılacaklar
- [x] Kalibrasyonda her kol için **maksimum açıyı kaydet** (3s pencerede tepe değer),
      `SessionData`'ya yaz (CalibRightMaxAngle, CalibLeftMaxAngle, CalibBothMaxAngle,
      CalibRightLeanShift, CalibLeftLeanShift). KalibrasyonManager artık piksel-fark
      "yoğunluk" yerine CalibPoseDetector'dan canlı açının tepesini okuyor.
- [x] Oyun eşiği = kişisel maksimumun **%75'i** (sabit 30° yerine). WebcamInputSource
      LoadCalibration ile per-kol eşik üretiyor; kalibre yoksa raisedAngleDeg varsayılan.
- [x] **Dinamik zorluk:** üst üste 3 başarı → oran +%5 (kişisel maks. %90 tavan);
      üst üste 2 kaçırma → oran −%5 (taban %50). CourseManager OnObstacleCleared/Passed
      olaylarına bağlı; sağ/sol/lean oranları birlikte kayar.
- [x] ROM çubuğu kişisel maksa göre dolar, hedef çizgisi kişisel eşiğe göre çizilir
      ve uyarlamayla kayar (RomBarUI).

### Bitti sayılır
- [x] İki farklı kalibrasyon (düşük/yüksek kol kaldırma) oyunda farklı eşik üretiyor.
      *(kod doğrulandı: CalibRightMaxAngle → RightThreshold = max·oran)*
- [x] Eşik değişimi HUD'da görünüyor (çubuktaki hedef çizgisi kayıyor).
      *(RomBarUI hedef çizgisi anchorY = threshFrac; uyarlamada güncellenir)*
- [x] Kalibrasyon atlanırsa makul varsayılan (raisedAngleDeg=30°) devreye giriyor.
      *(LoadCalibration: max<10° → defaultMax = raisedAngleDeg/0.75)*

**Durum: ✅ TAMAMLANDI (2026-06-12).** Not: Webcam ile canlı tam tur oynanıp
eşik kaymasının HUD'da görülmesi kullanıcı tarafından doğrulanacak. Lean kalibrasyonu
CalibPoseDetector'a eklenen LeanShift ile çalışır (Govde seansında kişisel eşik).

---

## M3 — Set–dinlenme ritmi ve rehab temposu

**Rehab ilkesi:** Gerçek seans yapısı: set → mola → set; kontrollü hareket hızlı savurmadan iyidir.

### Yapılacaklar
- [ ] Kursu **3 set × 5 toplama** olarak yapılandır; setler arasında **dinlenme bölgesi**
      (karakter kendi kendine manzaralı kısa yolda yürür, "Nefes al... harika gidiyorsun" mesajı, ~8-10s).
- [ ] `holdTime` rehab değerine çek (0.12 → 0.25s) — kontrollü kaldırışı ödüllendir.
- [ ] Engel/nesne aralıklarını zamana göre ayarla: hareketler arası en az ~4-5s
      (cooldown ile uyumlu, aceleye getirmeyen tempo).
- [ ] Basit yorgunluk göstergesi: set içinde ulaşılan tepe açılar düşüyorsa
      dinlenmede "+5 saniye mola" (zorunlu değil, mesajla).

### Bitti sayılır
- [ ] Oyun 3 set halinde akıyor, aralarda dinlenme bölgesi var.
- [ ] Dinlenme sırasında hiçbir girdi beklenmiyor, karakter kendiliğinden ilerliyor.
- [ ] Tempo testte "yetişemedim" hissi vermiyor (webcam ile oynanıp doğrulanacak).

---

## M4 — Karakter animasyonu + ses (RUBRİK: 10 + 10 PUAN)

**Rubrik gereği:** Animator Controller, Blend Tree, geçişler (10p) + ses/müzik (10p'lik kalemin parçası).
**Rehab katkısı:** Karakterin hareketi hastanın hareketini *yansıtırsa* ayna nöron etkisi — motivasyon artar.

### Yapılacaklar
- [ ] Kapsül yerine basit insansı model (ücretsiz asset, ör. Unity başlangıç karakteri
      veya Mixamo modeli) + koşma/zıplama/yan adım animasyonları.
- [ ] **Animator Controller**: Idle/Run Blend Tree (hız parametresi), Jump/DodgeL/DodgeR/
      LaneL/LaneR trigger geçişleri — rubrik sorusu "Animator vs kod tabanlı hareket"e hazır cevap.
- [ ] Toplama anında karakterin kolu kalkar (oyuncunun yaptığı hareketin yansıması —
      basit üst gövde katmanı/avatar mask yeterli, mükemmellik gerekmiyor).
- [ ] Ses: toplama "çın" sesi, set bitti tınısı, hafif arka plan müziği (ücretsiz/CC0),
      dinlenme bölgesinde sakin ambians. `AudioSource` + basit `AudioManager`.

### Bitti sayılır
- [ ] Karakter Blend Tree ile koşuyor; 5 aksiyonun animasyon geçişi çalışıyor.
- [ ] Toplama ve set geçişlerinde ses geliyor; müzik açma/kapama düğmesi var.
- [ ] FPS düşüşü yok (Stats penceresiyle bakılacak).

---

## M5 — İlerleme kaydı ve motivasyon ekranı (BONUS: KAYIT SİSTEMİ)

**Rehab ilkesi:** Hastayı geri getiren şey puan değil, kendi ölçülebilir iyileşmesini görmek.
**Rubrik:** "Kayıt sistemi" bonus puanı + UI kalemi.

### Yapılacaklar
- [ ] `PlayerPrefs` (veya JSON dosyası) ile seans geçmişi: tarih, seans tipi,
      toplanan sayısı, ortalama/tepe ROM açıları.
- [ ] SeansTamamlandi ekranını zenginleştir:
      - Egzersiz tipi başına toplama dökümü
      - "Bugünkü tepe açın: sağ 47° / sol 41°"
      - Önceki seansla karşılaştırma: "Geçen seferden +4° / +2 toplama!" (ilk seansta gizli)
- [ ] Yalnızca pozitif dil: kaçırılanlar hiçbir ekranda gösterilmez.

### Bitti sayılır
- [ ] Oyun kapatılıp açılınca önceki seans verisi duruyor.
- [ ] İkinci seans sonunda karşılaştırma satırı doğru hesaplanıyor.

---

## M6 — Cila, optimizasyon, dokümantasyon, sunum provası (RUBRİK: 25+15+5+5)

### Yapılacaklar
- [ ] Kod gözden geçirme: ölü kod temizliği (eski optik akış fallback gerekli mi?),
      isimlendirme tutarlılığı, açıklayıcı yorumlar, SOLID kontrolü
      (tek sorumluluk: tespit / yönlendirme / oyun mantığı / UI zaten ayrık — belgele).
- [ ] Hata yönetimi senaryoları: kamera yok / izin yok / model yok / kamera mid-game
      koparsa → oyun klavyeyle kesintisiz devam etmeli, Console'da exception sıfır.
- [ ] Optimizasyon kontrolü: GetPixels32 GC baskısı, gereksiz Update yok,
      Profiler ile 1 dk oynanış kaydı (sunumda "FPS analizini nasıl yaptınız?" sorusuna kanıt).
- [ ] **Proje raporu / README**: vizyon, gerçek egzersiz temeli, mimari şeması,
      rubrik sorularına hazır cevaplar (Coroutine vs Update, neden CharacterController,
      SOLID örnekleri, Raycast/trigger kullanımı, GC notları).
- [ ] Sunum provası: demo ortamı kontrol listesi (ışık, arka plan boş duvar,
      kamera açısı, klavye fallback hazır).

### Bitti sayılır
- [ ] Baştan sona kamerasız VE kameralı tam tur hatasız.
- [ ] README/rapor tamam; sunumda sorulabilecek 10 rubrik sorusunun yazılı cevabı var.
- [ ] Profiler ekran görüntüsü alınmış, belirgin FPS sorunu yok.

---

## Sıra ve durum takibi

| # | Milestone | Durum |
|---|---|---|
| M1 | Cezasız akış + toplama mekaniği | ✅ Tamamlandı (2026-06-11) |
| M2 | Kişisel ROM kalibrasyonu + uyarlanabilir eşik | ✅ Tamamlandı (2026-06-12) |
| M3 | Set–dinlenme ritmi ve rehab temposu | ⬜ Bekliyor |
| M4 | Karakter animasyonu + ses | ⬜ Bekliyor |
| M5 | İlerleme kaydı ve motivasyon ekranı | ⬜ Bekliyor |
| M6 | Cila, optimizasyon, dokümantasyon, sunum | ⬜ Bekliyor |

> Not: M4 görsel olarak en "gösterişli" adım ama M1-M2-M3 oyunun *kimliğini* değiştiren
> adımlar. Sıra bilinçli: önce rehab çekirdeği, sonra rubrik puan kalemleri.
