# Untai

Prototipe platformer 2.5D untuk **Project EAS mata kuliah Game Cerdas**, kelompok **Mi Ayam**.

- Engine: **Unity 6000.3.23f1** (URP, 3D)
- Dosen: Dr. Eng. Darlis Herumurti, S.Kom., M.Kom.

## Anggota

| Nama | NRP |
|---|---|
| Dimas Setiaji | 5025241056 |
| Indra Wahyu Tirtayasa | 5025241108 |
| Brave Juliada | 5025241140 |

## Konsep

Platformer 2.5D: model dan kamera 3D, gerak hanya di bidang X dan Y (sumbu Z dikunci).
Pemain membawa **benang** berpanjang terbatas yang terikat pada checkpoint terakhir dan terurai
**mengikuti jalur yang dilalui pemain**, serta dapat dipakai untuk **mengayun dari jangkar** melewati celah. Level dirakit otomatis dari **chunk**
berdasarkan **seed** (PCG), tingkat kesulitan disesuaikan oleh **DDA** dari performa pemain,
dan musuh memiliki AI (**Penjaga** dengan HFSM, **Ngengat** dengan Utility AI, **Gunting** penjaga jangkar) yang perilakunya dipengaruhi DDA.

Alur integrasi yang ditampilkan di layar:

```
Player Performance -> DDA -> parameter PCG & Game AI -> Perubahan Gameplay
```

Inspirasi mekanik benang: *Unravel Two* (Coldwood Interactive). Untai **bukan tiruan**:
tidak memakai nama, karakter, level, maupun aset dari game tersebut. Seluruh model karakter dan objek
(Gelendong, Penjaga, Ngengat, Gunting, dan properti level) adalah desain orisinal yang dibuat di Blender.

## Peta Modul

| Modul | Folder | Peran |
|---|---|---|
| Player | `Assets/Scripts/Player` | Gerak samping, lompat variabel, nyawa, respawn |
| Thread | `Assets/Scripts/Thread` | Sumber daya benang, render benang, ayunan jangkar |
| Level | `Assets/Scripts/Level` | Checkpoint, kill zone, goal, jebakan, `LevelBuilder`/`ChunkBuilder` (instansiasi prefab per chunk) |
| PCG | `Assets/Scripts/PCG` | Data chunk, perakit chunk berbobot berbasis seed, validasi jangkauan (BFS), constraint penempatan (`PlacementRules`) |
| DDA | `Assets/Scripts/DDA` | Pencatat performa, skor kesulitan rolling window, pemetaan ke parameter |
| AI | `Assets/Scripts/AI` | Penjaga (HFSM + perception + memory), Ngengat (Utility AI + A\* + steering), Gunting (FSM penjaga jangkar), `AIProfile` (perilaku dari DDA), `Perception2D` (Line of Sight), `NavGrid2D` (grid + A\*), `Steering2D`, spawner |
| Data | `Assets/Scripts/Data` | `GameplayParameters` (sumber tunggal parameter) dan `PrefabLibrary` (daftar prefab) |
| Debug | `Assets/Scripts/Debug` | HUD debug (OnGUI bergaya panel flanel, F1 tampil/sembunyi) dan tombol demo |
| UI | `Assets/Scripts/UI` | `UiTheme` (satu sumber gaya), `PlayerHud` uGUI (nyawa kancing, gulungan benang, level dan seed, umpan balik), `PauseMenuView`, `ScreenFader` (transisi), Title Screen |
| Title | `Assets/Scripts/Title` | `TitleManager`: tombol Title Screen dan kolom seed opsional |
| CameraRig | `Assets/Scripts/CameraRig` | Kamera follow samping, screen shake dan zoom ayun |
| Fx | `Assets/Scripts/Fx` | Game feel: efek partikel kain/wol, hitstop, reduce motion, bayangan pendaratan |
| Core | `Assets/Scripts/Core` | `GameDirector` (perakit sistem dan game loop), event global, input, `GameLaunch` (seed dari Title Screen) |
| Editor | `Assets/Scripts/Editor` | Menu Untai: generator chunk, prefab, material, dan isi scene |
| Prefab | `Assets/Prefabs/{Characters,Level,Thread,UI}` | Player, Enemy / Platform, Checkpoint, Goal, Trap, KillZone / Anchor, ThreadPickup |
| Material | `Assets/Materials` | Satu material per warna (pemain, state enemy, tingkat platform, dll.) |

Detail struktur folder: [docs/STRUCTURE.md](docs/STRUCTURE.md).

## Status

Prototipe siap demo (Project EAS). Yang sudah berjalan:

- [x] Gerak samping 2.5D, lompat variabel, coyote time, kamera follow
- [x] Benang terikat checkpoint (sumber daya), render benang, ayunan jangkar sederhana
- [x] Checkpoint, kill zone, jebakan, goal, respawn
- [x] **PCG**: 19 chunk (mudah/sedang/sulit, 4 ayun wajib, 2 benang boros, 1 peti) + tutorial ayun,
  perakit weighted ber-seed, tolak sambungan, validasi BFS (ayunan wajib dan tinggi peti diperhitungkan)
- [x] **DDA**: rolling window performa, tiga kondisi, pemetaan parameter dengan clamp dan step limit
- [x] **Game AI**: Penjaga HFSM (Patrol, Investigate, Chase, Attack, Retreat, Return) dengan perception dan memory,
  Ngengat Utility AI yang menggigit benang, Gunting yang memutus benang saat pemain berayun, dan `AIProfile` yang mengubah keputusan AI sesuai DDA
- [x] **Perception & navigasi**: Line of Sight (raycast) untuk Penjaga dan Gunting, pathfinding A\* di grid 2D dan
  steering (Seek, Arrive, Separation) untuk Ngengat, garis debug LOS dan jalur di Game view
- [x] HUD debug (alur Performance -> DDA -> Parameter -> Gameplay), tombol demo, game loop antar level
- [x] Benang berbasis jalur (terurai mengikuti jejak, tergulung saat mundur), pickup gulungan benang
- [x] Benang sebagai alat wajib: anggaran ketat, chunk ayun wajib, tarik peti untuk pijakan, peringatan benang menipis
- [x] HUD pemain (nyawa, bar benang, level dan seed) dengan umpan balik damage
- [x] Title Screen ke Untai_Main (seed acak, seed tetap, atau seed dari kolom input), Esc kembali ke Title
- [x] Constraint penempatan musuh dan pickup (zona mendarat ayunan, Gunting hanya di chunk berjangkar,
  Ngengat hanya bila anggaran benang cukup, pickup di rute berisiko)
- [x] Regenerasi seed sama di dua difficulty, ditampilkan berdampingan (F10)
- [x] Kurva ketegangan (PCG lapis makro: bangun, istirahat, puncak sebelum goal) dan validasi anggaran benang
  (BFS dan jarak checkpoint tahan satu gigitan Ngengat)
- [x] Model pemain **Gelendong** (kumparan kayu ber-rig) dengan animasi Idle, Run, Jump, Fall, Land, Swing
- [x] Model **Penjaga** (bantal jarum ber-rig) dengan animasi Walk, Run, Look, AttackWindup, AttackLunge, Retreat
- [x] Model **Gunting** (gunting jahit berwajah kancing) dengan bilah yang dibuka-tutup kode
- [x] Model **Ngengat** (pompom flanel bersayap kain) dengan sayap yang dikepakkan kode
- [x] Model **Jangkar** (kancing kayu berjahit silang) dengan muka kancing yang menyala saat terjangkau
- [x] Model **Checkpoint** (tiang gulungan) dengan lilitan benang yang berubah hijau dan berputar saat aktif
- [x] Model **Pickup** gulungan benang (bola wol merah muda ditusuk jarum)
- [x] Model **Peti tarik** (kotak jahit berpanel) dengan panel kain yang menyala saat bisa dikait
- [x] Model **Jebakan** (bantalan flanel merah ditancapi jarum tegak)
- [x] Model **Goal** (gerbang tumpukan gulungan) dengan medali kancing emas yang berputar
- [x] Model **Platform** (gulungan kain di papan) yang disusun 9-slice per ukuran tanpa melar
- [x] **Polish visual Batch 1**: latar gradien senja, lighting hangat, fog, post-processing, MSAA, SSAO,
  emisi sorotan, dan benang bertekstur wol berpilin
- [x] **Polish visual Batch 2**: latar berlapis (dinding wallpaper berjendela di kejauhan dengan parallax, meja kerja
  berisi perkakas jahit raksasa di tengah, jarum dan pita yang sesekali lewat di depan kamera), deterministik dari seed
- [x] **Post-processing** hangat dan lembut: profil `VP_Untai` (Neutral, color grading hangat, Bloom khusus sorotan,
  Vignette cokelat, DoF latar jauh), SSAO, SMAA, dan Volume di `Untai_Main` serta `TitleScreen`
- [x] **Material bahan**: kain, wol, kayu, logam, kertas, dan kilap dengan normal map prosedural (tenun, serat wol,
  serat kayu) lewat menu **Untai > Setup Material Polish**
- [x] **Shading toon dan outline**: Shader Graph `SG_UntaiToon` (pita cahaya lembut, bayangan URP, rim hangat) dan
  outline cokelat tua di karakter serta objek interaktif lewat menu **Untai > Setup Toon Shading**
- [x] **Polish benang**: tekstur pilinan berbulu dengan normal map serat dan outline cokelat tua, status lewat warna
  (menipis pucat lalu merah berdenyut, tegang bergetar, garis kait lebih terang dan tebal), kilat dan sentakan saat
  digigit Ngengat, potongan benang yang jatuh saat diputus Gunting, dan partikel serat wol lewat menu
  **Untai > Setup Thread Polish** (lihat [Tampilan benang](#tampilan-benang))
- [x] **Game feel**: debu kapas saat lompat dan mendarat, serat wol dan kedip putih saat kena damage, kilau dan
  spiral benang saat pickup, konfeti benang di checkpoint dan goal, jejak angin saat lepas ayunan, debu melayang,
  screen shake berbasis trauma, zoom saat berayun, hitstop, squash and stretch Gelendong, dan bayangan bulat penanda
  pendaratan, dengan toggle `reduceMotion` (lihat [Game Feel](#game-feel)) lewat menu **Untai > Setup Game Feel FX**
- [x] **UI bertema kerajinan jahit**: satu sumber gaya `UiTheme`, panel flanel berjahit putus-putus dengan sudut bulat
  dan bayangan lembut, HUD uGUI (nyawa kancing yang retak dan jatuh, gulungan benang yang menyusut), menu pause uGUI
  dengan navigasi keyboard/gamepad, Title Screen dengan Gelendong idle, panel HUD debug senada, dan transisi layar
  (lihat [UI dan HUD](#ui-dan-hud)) lewat menu **Untai > Setup UI**
- [ ] Font bertema (rounded/tulisan tangan, OFL) belum ada di repo: UI memakai LiberationSans sementara
  (lihat [Font](#font))
- [ ] Companion Utility AI, aset visual lain, audio (belum, opsional)

## Cara Menjalankan

1. Buka proyek dengan **Unity 6000.3.23f1**.
2. Buka scene `Assets/Scenes/TitleScreen.unity` lalu tekan **Play**. Alur scene (mouse, atau Atas/Bawah dan Enter):
   - **Mulai**: membuka `Untai_Main` dengan seed acak (atau seed dari kolom input bila diisi).
   - **Mulai dengan Seed**: membuka `Untai_Main` dengan seed tetap 12345 (atau seed dari kolom input).
   - **Keluar**: keluar dari game. Di dalam permainan, **Esc** membuka menu pause (ada **Kembali ke Title**).
3. `Untai_Main.unity` juga bisa dimainkan langsung (seed acak karena `GameDirector.randomStartSeed = true`).
   Hierarchy scene berisi `GameDirector`, `Player` (instance prefab), `Main Camera` (dengan
   `SideFollowCamera`), `KillZone`, `Directional Light`, dan `Global Volume`. Objek level hasil PCG
   dibuat saat Play di bawah `GeneratedLevel`. Scene tanpa `GameDirector` (misal `SampleScene`) tidak
   lagi membuat game otomatis.
4. Prefab, material, `PrefabLibrary`, dan isi scene sudah ada di repo. Bila ada yang terhapus,
   jalankan menu **Untai > Build Prefabs and Scene** (aman diulang: prefab yang sudah diedit tidak ditimpa).
   Aset chunk dibuat lewat **Untai > Generate Sample Chunks** (juga otomatis saat Editor dimuat).

## Langkah Manual

Sebagian besar pengaturan sudah otomatis. Yang masih perlu dilakukan sendiri:

**Wajib (sekali, setelah clone/pull)**

1. Buka proyek di **Unity 6000.3.23f1** dan tunggu impor selesai. Jika Editor sudah terbuka saat pull,
   klik jendela Unity agar file baru ter-import dan skrip ter-compile.
2. Buka `Assets/Scenes/Untai_Main.unity`. Unity membuka scene terakhir yang dipakai (sering
   `SampleScene`), jadi scene utama harus dibuka manual sekali. Scene lain tetap bisa dimainkan,
   tetapi Hierarchy-nya tidak berisi objek Untai.
3. Tekan **Play** dan pastikan HUD muncul (seed, panel [1] sampai [5]). Klik jendela Game agar tombol
   keyboard (A/D, Space, F1 sampai F9) terbaca.

**Opsional / bila diperlukan**

- **Aset chunk:** Editor membuat `Assets/Data/Resources/Untai/Chunks/*.asset` otomatis saat proyek dimuat.
  File ini tidak wajib (game memakai definisi chunk dari kode bila tidak ada), tetapi boleh di-commit:
  `git add Assets/Data/Resources/Untai/Chunks`.
- **Prefab atau material terhapus:** jalankan **Untai > Build Prefabs and Scene**. Hanya aset yang hilang
  yang dibuat ulang; prefab yang sudah diedit dan slot PrefabLibrary yang sudah terisi tidak ditimpa.
- **Objek tampil sebagai primitif polos, bukan prefab:** pilih `GameDirector` di Hierarchy dan pastikan field
  `Prefabs` berisi `PrefabLibrary` dan `Parameters` berisi `GameplayParameters` (keduanya di
  `Assets/Data/Resources/Untai`). Jika kosong, game memakai fallback primitif.
- **Build Settings:** urutan otomatis `TitleScreen` (indeks 0) lalu `Untai_Main`. Jika belum, jalankan
  **Untai > Fix Build Settings Scene Order**.
- **Title Screen:** bila tombol tidak membuka `Untai_Main` atau kolom seed belum ada, jalankan
  **Untai > Fix Title Wiring** (mengatur `TitleManager`, `randomStartSeed`, Build Settings, membuat kolom input seed,
  dan memastikan onClick ketiga tombol tanpa menggandakan listener). Tata letak bertema diatur **Untai > Setup UI**.
- **UI (HUD, menu pause, transisi, Title Screen):** jalankan **Untai > Setup UI** setelah mengubah `UiTheme` atau
  menaruh font baru. Tanpa menu ini game tetap jalan: HUD, menu pause, dan transisi dibangun dari kode saat Play.
- **Prefab pickup benang dan peti tarik:** jalankan **Untai > Build Prefabs and Scene** sekali agar
  `ThreadPickup.prefab` dan `PullCrate.prefab` dibuat dan dipasang di `PrefabLibrary`. Tanpa prefab,
  keduanya tetap muncul sebagai primitif.
- **Aset chunk baru:** chunk W1 sampai W4, B1, B2, dan C1 langsung dipakai dari definisi kode. Jalankan
  **Untai > Generate Sample Chunks** bila ingin membuat atau memperbarui aset `.asset`-nya untuk diedit di Inspector.
- **Input:** proyek memakai Input System saja (`Project Settings > Player > Active Input Handling` =
  Input System Package). Jangan diganti ke Input Manager lama, karena input dibaca lewat Input System.
- **Ruang disk:** Unity butuh ruang kosong untuk cache dan impor paket. Bila muncul error `ENOSPC` atau
  `no space left on device`, kosongkan drive tempat proyek dan drive C: (cache Unity).
- **Mengganti model dummy:** lihat bagian [Prefab dan PrefabLibrary](#prefab-dan-prefablibrary) di bawah.
  Setelah mengedit prefab, simpan prefab tersebut. Tidak perlu menjalankan ulang menu builder.

## Prefab dan PrefabLibrary

```
Assets/Prefabs/Characters/  Player.prefab   Enemy.prefab    Scissors.prefab (dibuat menu Setup Gunting Model)
                            Moth.prefab (dibuat menu Setup Ngengat Model)
Assets/Prefabs/Level/       Platform.prefab Checkpoint.prefab Goal.prefab Trap.prefab KillZone.prefab PullCrate.prefab
Assets/Prefabs/Thread/      Anchor.prefab   ThreadPickup.prefab
Assets/Data/Resources/Untai/PrefabLibrary.asset   (referensi semua prefab + ukuran dasar platform)
```

- **Cara kerja:** `GameDirector` memegang referensi `PrefabLibrary` dan `GameplayParameters` di Inspector.
  Builder runtime (`LevelBuilder`, `ChunkBuilder`, `EnemySpawner`, `PlayerMotor.Spawn`) meng-*Instantiate*
  prefab dari slot pustaka; posisi dan ukuran platform tetap dari data chunk. Jika pustaka atau slot kosong,
  builder membuat primitif dari kode (fallback), jadi game tetap jalan.
- **Mengubah warna:** edit material di `Assets/Materials` (misal `M_PlatformHard`, `M_EnemyChase`) atau ganti
  field material pada komponen prefab (`PlatformVisual`, `EnemyBrain`, `Anchor`, `Checkpoint`).
- **Mengganti model dummy:** buka prefab (misal `Player.prefab`), tambahkan model sebagai child, lalu matikan
  atau hapus `MeshRenderer` kapsul. **Jangan hapus** collider dan komponen skripnya (`PlayerMotor`,
  `ThreadController`, `ThreadRenderer`, `PlayerHealth`, `ThreadSwing`, `Rigidbody`). Untuk enemy, arahkan
  `EnemyBrain.bodyRenderer` ke renderer model baru agar warna state tetap terlihat.
- **Prefab baru:** buat prefab sendiri lalu seret ke slot di `PrefabLibrary`; slot yang terisi tidak diubah
  oleh menu builder.

## Model Pemain (Gelendong)

Pemain berupa makhluk kumparan kayu: badan gelendong dililit benang, kepala manik kayu dengan ujung
benang keriting di ubun-ubun. Desain orisinal untuk Untai (bukan boneka benang ala Unravel).

```
Art/Blender/Gelendong.blend                      sumber model, rig, dan animasi (di luar Assets)
Art/Blender/preview/                             render preview model dan pose animasi
Assets/Art/Characters/Gelendong/Gelendong.fbx    hasil ekspor untuk Unity
Assets/Art/Characters/Gelendong/AC_Gelendong.controller   dibuat oleh menu setup
```

- **Ukuran:** tinggi sekitar 1,95 unit, lebar 0,93 unit, muat di kapsul pemain 1 x 2. Pivot di telapak kaki,
  dipasang sebagai child `Model` pada `Player.prefab` di y = -1 (center kapsul = 0).
- **Rig:** 14 tulang (Root, Body, Spool, Head, Tuft_01/02, Arm.L/R, Leg.L/R, Foot.L/R, Thread_01/02).
  Bagian kayu kaku; squash/stretch hanya lewat skala tulang `Spool` sehingga aman di Unity.
- **Animasi (24 fps):** Idle 48f (loop), Run 12f (loop), Jump 8f, Fall 16f (loop), Land 10f, Swing 24f (loop).
- **Pemasangan:** jalankan menu **Untai > Setup Gelendong Player Model**. Menu ini mengatur impor FBX
  (Generic, nama dan loop klip), membuat `AC_Gelendong.controller`, membuang visual kapsul dan "Eye" dari
  `Player.prefab` (renderer dibuang, bukan dimatikan, karena `PlayerHealth` menyalakan ulang semua renderer
  saat berkedip), memasang model, dan menambahkan `PlayerAnimator`. Aman diulang setelah ekspor ulang.
- **`PlayerAnimator`:** mengisi parameter Animator `Speed`, `VerticalSpeed`, `Grounded`, `Swinging`, dan
  `RunSpeedMul` dari `PlayerMotor` dan `ThreadSwing`, serta memutar model menghadap arah gerak dengan serong
  30 derajat ke kamera (`yawTowardCamera`). Bila model terbalik arah, ubah `modelYawOffset` (misal 180).
- **Ekspor ulang dari Blender:** pilih `Gelendong_Rig` dan `Gelendong_Mesh`, FBX dengan Apply Scalings
  "FBX All", Forward -Z, Up Y, tanpa leaf bones, Bake Animation dengan All Actions. Potongan model sebelum
  digabung tersimpan di koleksi tersembunyi `Gelendong_Parts_Backup`.

## Model Penjaga (Bantal Jarum)

Penjaga berupa bantal jarum kain bergalur enam yang dililit benang oranye, bermata kancing hitam dengan alis
jahitan, bertopi kancing kayu bermahkota peniti, berlengan kayu pendek, dan berkaki bidal kuningan.
Peniti di kepala memberi alasan menyeruduk saat menyerang. Desain orisinal untuk Untai.

```
Art/Blender/Penjaga.blend                        sumber model, rig, dan animasi (di luar Assets)
Art/Blender/preview/penjaga_preview.png          render preview model
Art/Blender/preview/penjaga_animations.png       pose kunci (baris: Walk, Run, Look, AttackWindup, AttackLunge, Retreat)
Assets/Art/Characters/Penjaga/Penjaga.fbx        hasil ekspor untuk Unity
Assets/Art/Characters/Penjaga/AC_Penjaga.controller   dibuat oleh menu setup
```

- **Ukuran:** tinggi sekitar 1,55 unit, badan selebar 0,88 unit (peniti samping sampai 1,06), muat di kapsul
  Penjaga 0,9 x 1,6. Sekitar 14,6 ribu segitiga, satu mesh dengan 11 slot material.
- **Pivot dan skala:** pivot di telapak kaki, depan menghadap -Y di Blender. Root `Enemy.prefab` tetap
  berskala (0,9; 0,8; 0,9) agar collider tidak berubah, jadi child `Model` dipasang di dasar kapsul (y lokal -1)
  dengan skala kebalikannya (1/0,9; 1/0,8; 1/0,9). Skala X dan Z sama, jadi putaran yaw tidak menimbulkan shear.
- **Warna state:** kain badan ada di slot material pertama (`M_Penjaga_Body`), sehingga
  `EnemyBrain.bodyRenderer` yang mengganti `sharedMaterial` hanya mewarnai kain. Benang, kancing, kayu,
  kuningan, dan peniti tetap netral. Kedipan putih saat ancang-ancang juga hanya mengenai kain.
- **Rig:** 8 tulang (Root, Body, Cushion, Crown, Arm.L/R, Leg.L/R), bobot kaku per bagian. Squash/stretch
  hanya lewat skala tulang daun `Cushion` (kain, wajah, peniti badan). Mahkota peniti (`Crown`) adalah anak
  `Body`, dan animasi menggeser `Crown` mengikuti tinggi kain.
- **Animasi (24 fps):** Walk 24f (loop), Run 16f (loop), Look 48f (loop, menoleh kiri-kanan),
  AttackWindup 12f (loop, jongkok gemetar dengan peniti tertarik ke belakang), AttackLunge 10f (menyeruduk
  dengan peniti di depan), Retreat 16f (loop, mundur condong ke belakang dengan lengan menjaga).
- **Pemasangan:** jalankan menu **Untai > Setup Penjaga Model**. Menu ini:
  - mengatur impor FBX (Generic, nama dan loop klip);
  - membuat `AC_Penjaga.controller`;
  - membuang visual kapsul dan "Visor" dari `Enemy.prefab` (renderer dibuang, bukan dimatikan);
  - memasang model;
  - mengarahkan `bodyRenderer` ke renderer model;
  - menambahkan `EnemyAnimator`.

  Collider, label state, dan `EnemyBrain` tidak disentuh. Aman diulang setelah ekspor ulang.
- **`EnemyAnimator`:** memilih klip lewat parameter int `Action` dan mengatur tempo lewat `MoveSpeedMul`
  sesuai kecepatan:

  | State EnemyBrain | Klip |
  |---|---|
  | Patrol, Investigate, Return | Walk saat bergerak, Look saat diam |
  | Chase, Flank | Run saat bergerak, Look saat tertahan di tepi platform |
  | Attack | AttackWindup selama ancang-ancang, AttackLunge saat menerjang |
  | Retreat | Retreat |

  Model menghadap arah gerak dengan serong 30 derajat ke kamera. Saat Attack dan Retreat, model selalu
  menghadap pemain, mengikuti arah pandang `EnemyBrain`. Bila model terbalik arah, ubah `modelYawOffset`.
- **Ekspor ulang dari Blender:** pilih `Penjaga_Rig` dan `Penjaga_Mesh`, lalu ekspor FBX dengan pengaturan:
  - Apply Scalings "FBX All";
  - Forward -Z, Up Y;
  - tanpa leaf bones;
  - Bake Animation dengan All Actions.

  Saat menggabung ulang potongan, kain badan harus menjadi objek aktif agar tetap di slot material pertama.
  Potongan sebelum digabung tersimpan di koleksi tersembunyi `Penjaga_Parts_Backup`.

## Model Gunting (Kancing Galak)

Gunting berupa gunting jahit dengan bilah baja lebar dan gagang kayu walnut yang cincinnya dililit benang
oranye. Kepala sekrupnya adalah kancing kayu besar berwajah: mata melirik ke ujung bilah, alis marah, dan
mulut cemberut. Wajah ada di sekrup sehingga selalu tegak dan terlihat walau bilah terbuka lebar. Desain
orisinal untuk Untai.

```
Art/Blender/Gunting.blend                        sumber model (di luar Assets)
Art/Blender/scripts/gunting_build.py             skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/gunting_preview.png          render preview (patrol 14 derajat, ancang-ancang 45 derajat, serong)
Assets/Art/Characters/Gunting/Gunting.fbx        hasil ekspor untuk Unity
Assets/Prefabs/Characters/Scissors.prefab        dibuat oleh menu setup
```

- **Ukuran:** panjang sekitar 1,02 unit (ujung bilah +0,56, cincin -0,46 dari sekrup), tinggi 0,38 saat tertutup,
  tebal 0,17 termasuk wajah. Kira-kira sebesar primitif lama (bilah 0,95), sehingga jangkauan potong tetap masuk akal.
- **Struktur:** statis, tanpa armature. `Hub` (kancing berwajah) diam; `BladeA` (bilah atas) dan `BladeB` (bilah
  bawah) berpivot tepat di sekrup dengan rotasi lokal identitas saat tertutup. Gagang (`HandleA`, `HandleB`)
  adalah anak bilahnya, jadi ikut berputar. `ScissorsBrain` tetap membuka-tutup bilah dengan
  `Euler(0, 0, ±open)`.
- **Warna state:** renderer `BladeA` dan `BladeB` hanya berisi baja (satu slot material), sehingga
  `sharedMaterial` per state dan kedipan putih-merah saat Strike hanya mewarnai bilah. Gagang, benang, dan
  kancing tetap netral.
- **Pemasangan:** jalankan menu **Untai > Setup Gunting Model**. Menu ini:
  - mengatur impor FBX (statis, tanpa animasi, `bakeAxisConversion`);
  - membuat `Scissors.prefab` berisi `ScissorsVisual` dan child `Model` (tanpa rotasi; FBX sudah menghadap kamera);
  - mengisi slot `scissors` di `PrefabLibrary`.

  Aman diulang setelah ekspor ulang. Bila slot kosong atau prefab tidak lengkap, `ScissorsBrain.Create` kembali
  membuat bola dan dua kubus seperti sebelumnya.
- **`ScissorsVisual`:** komponen di root prefab yang menyimpan transform `bladeA`/`bladeB` dan renderer
  bilahnya. `ScissorsBrain.Create` mengambil referensi dari sini.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/gunting_build.py -- <root proyek>`.
  Skrip membangun ulang model, merender preview, menyimpan `.blend`, mengekspor FBX (objek model saja, Apply
  Scalings "FBX All", Forward -Z, Up Y, tanpa leaf bones), lalu memverifikasi dengan impor ulang.

## Model Ngengat (Pompom Flanel)

Ngengat berupa pompom flanel bulat berbulu dengan mata hitam besar berkilat, kelopak miring yang membuatnya
tampak nakal, seringai miring dengan dua gigi tonggos, dan seutas benang oranye curian yang menjuntai dari
mulutnya. Sayapnya potongan flanel krem dan karamel berjahit jelujur, dengan kancing kayu yang dijahit silang
benang oranye sebagai "mata" sayap; sayap belakang kiri bekas tergigit. Antena berbulu dan empat kaki kecil
menjuntai di bawah badan. Desain orisinal untuk Untai.

```
Art/Blender/Ngengat.blend                        sumber model (di luar Assets)
Art/Blender/scripts/ngengat_build.py             skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/ngengat_preview.png          render preview (sayap naik, sayap turun, serong)
Assets/Art/Characters/Ngengat/Ngengat.fbx        hasil ekspor untuk Unity
Assets/Prefabs/Characters/Moth.prefab            dibuat oleh menu setup
```

- **Ukuran:** badan sekitar 0,49 x 0,50 unit (tebal 0,42), bentang sayap sekitar 1,32 unit saat netral, tinggi
  dari ujung benang sampai ujung antena sekitar 0,70 (y -0,32 sampai +0,38). Kira-kira sebesar primitif lama
  (badan 0,5, bentang 1,25), dan label aksi di y +0,9 tetap di atas antena.
- **Pivot:** pusat badan di origin, sama dengan bola primitif lama, jadi posisi sarang dan jarak sentuh 0,9
  tidak berubah. Ngengat tidak punya collider.
- **Struktur:** statis, tanpa armature. `Body` (badan pompom), `Face` (mata, mulut, gigi, benang), `Antennae`,
  `Legs`, `WingL`, dan `WingR` adalah objek terpisah di bawah `Model`. Sayap terbentang di bidang XY (menghadap
  kamera) dengan pivot tepat di pangkal sayap, di belakang badan (x ±0,10, y +0,03, z +0,075 dalam koordinat
  Unity), rotasi lokal identitas saat netral. `MothBrain.Flap` tetap memutar sayap dengan `Euler(0, 0, ±a)`
  sehingga kepakan terlihat penuh dari kamera.
- **Warna aksi:** renderer `Body` hanya berisi badan berbulu (satu slot material), sehingga `sharedMaterial` per
  aksi (Wander, Makan benang, Kabur, Pulang) dan warna KO mewarnai seluruh pompom. Wajah, antena, kaki, dan sayap
  tetap netral.
- **Pemasangan:** jalankan menu **Untai > Setup Ngengat Model**. Menu ini:
  - mengatur impor FBX (statis, tanpa animasi, `bakeAxisConversion`);
  - membuat `Moth.prefab` berisi `MothVisual` dan child `Model` (tanpa rotasi; FBX sudah menghadap kamera);
  - mengisi slot `moth` di `PrefabLibrary`.

  Aman diulang setelah ekspor ulang. Bila slot kosong atau prefab tidak lengkap, `MothBrain.Create` kembali
  membuat bola dan dua kubus seperti sebelumnya.
- **`MothVisual`:** komponen di root prefab yang menyimpan `bodyRenderer`, `wingL`, dan `wingR`.
  `MothBrain.Create` mengambil referensi dari sini.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/ngengat_build.py -- <root proyek>`.
  Skrip membangun ulang model, merender preview, menyimpan `.blend`, mengekspor FBX (objek model saja, Apply
  Scalings "FBX All", Forward -Z, Up Y, tanpa leaf bones), lalu memverifikasi dengan impor ulang.

## Model Jangkar (Kancing Kait)

Jangkar berupa kancing kayu besar berlubang empat yang menghadap kamera, dijahit silang benang oranye di
tengahnya, dengan jahitan jelujur di bibir kayu dan cincin kuningan kecil di tepi atas sebagai "mata" kait.
Benang pemain terkait tepat di silang jahitan, jadi terbaca seperti benang yang dimasukkan ke lubang kancing.
Desain orisinal untuk Untai.

```
Art/Blender/Jangkar.blend                        sumber model (di luar Assets)
Art/Blender/scripts/jangkar_build.py             skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/scripts/untai_common.py              helper bersama skrip model statis (bmesh, preview, ekspor)
Art/Blender/preview/jangkar_preview.png          render preview (idle, terjangkau, serong)
Assets/Art/Thread/Jangkar/Jangkar.fbx            hasil ekspor untuk Unity
```

- **Ukuran:** diameter 0,70 unit (0,79 dengan cincin kait di atas), tebal 0,16. Sedikit lebih besar dari bola
  primitif lama (0,6) supaya mudah dibidik. Sekitar 7,8 ribu segitiga.
- **Pivot dan skala:** pusat kancing di origin, sama dengan pusat transform `Anchor`, jadi titik kait benang,
  jangkauan, dan posisi patroli Gunting (1,1 unit di atas) tidak berubah. Root `Anchor.prefab` tetap berskala
  0,6, jadi child `Model` diberi skala kebalikannya (1/0,6) agar tampil 1:1. Jangkar tidak punya collider.
- **Struktur:** statis, tanpa armature. `Face` (muka kancing) dan `Rim` (bibir kayu, lubang, jahitan, cincin
  kuningan) adalah objek terpisah di bawah `Model`.
- **Warna terjangkau:** renderer `Face` hanya berisi muka kancing (satu slot material) dan menjadi
  `Anchor.targetRenderer`, jadi `idleMaterial` (biru muda) dan `highlightMaterial` (kuning) mewarnai muka
  kancing. Bibir kayu dan benang tetap netral.
- **Pemasangan:** jalankan menu **Untai > Setup Jangkar Model**. Menu ini:
  - mengatur impor FBX (statis, tanpa animasi, `bakeAxisConversion`);
  - membuang renderer bola dari root `Anchor.prefab` (dibuang, bukan dimatikan) dan memasang child `Model`
    (tanpa rotasi; FBX sudah menghadap kamera);
  - mengarahkan `targetRenderer` ke `Face` dan memasang `idleMaterial` di sana.

  Bila `Anchor.prefab` belum ada, menu menjalankan `PrefabBuilder.BuildAssets` dulu. Aman diulang setelah
  ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/jangkar_build.py -- <root proyek>`.
  Skrip membangun ulang model, merender preview, menyimpan `.blend`, mengekspor FBX (objek model saja, Apply
  Scalings "FBX All", Forward -Z, Up Y, tanpa leaf bones), lalu memverifikasi dengan impor ulang.

## Model Checkpoint (Tiang Gulungan)

Checkpoint berupa tiang kayu bubut di atas alas bundar berlapis flanel hijau berjahit jelujur. Di puncaknya
gulungan benang besar berdiri tegak di pin kuningan, seperti pin gulungan mesin jahit, dengan dua piringan kayu
bertakik. Di ketinggian 1 unit ada pasak kayu yang menjorok ke kamera, dililit ujung benang oranye yang turun dari
gulungan: di sinilah simpul benang pemain (`ThreadKnot`) tertambat. Desain orisinal untuk Untai.

```
Art/Blender/Checkpoint.blend                     sumber model (di luar Assets)
Art/Blender/scripts/checkpoint_build.py          skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/checkpoint_preview.png       render preview (idle, aktif, serong)
Assets/Art/Level/Checkpoint/Checkpoint.fbx       hasil ekspor untuk Unity
```

- **Ukuran:** tinggi 1,96 unit (gulungan di y 1,42 sampai 1,78, pusat y 1,6 seperti primitif lama), alas
  selebar 0,84, piringan selebar 0,72. Pasak menjorok sampai z -0,57. Semua di dalam trigger 1,2 x 2,5 x 3.
  Sekitar 23 ribu segitiga.
- **Pivot:** di tanah, di tengah tiang. Pasak tambat tepat di y 1 (`Checkpoint.tetherHeight`), dan ujungnya
  berada di dalam simpul benang yang digambar di z -0,6 (`ThreadRenderer.LineZ`).
- **Struktur:** statis, tanpa armature. `Base` (alas, tiang, pin, pasak, ujung benang) diam. `Reel` (dua
  piringan) berpivot di pusat gulungan dengan sumbu putar Y lokal, dan `Spool` (lilitan benang) adalah anaknya.
- **Warna aktif:** renderer `Spool` hanya berisi lilitan benang (satu slot material) dan menjadi
  `Checkpoint.spool`, jadi `idleMaterial` (abu) dan `activeMaterial` (hijau) mewarnai seluruh lilitan. Helai
  lilitan silang membuat putaran gulungan terlihat.
- **`CheckpointVisual`:** komponen di root prefab yang memutar `Reel` saat checkpoint aktif: cepat sesaat
  setelah disentuh (`burstSpeed`), lalu melambat ke putaran pelan (`activeSpeed`). Murni visual.
- **Pemasangan:** jalankan menu **Untai > Setup Checkpoint Model**. Menu ini:
  - mengatur impor FBX (statis, tanpa animasi, `bakeAxisConversion`);
  - membuang child primitif `Pole` dan `Spool` dari `Checkpoint.prefab` dan memasang child `Model`;
  - mengarahkan `spool` ke renderer `Spool` dan memasang `idleMaterial` di sana;
  - menambahkan `CheckpointVisual`.

  Trigger dan `Checkpoint` tidak disentuh. Aman diulang setelah ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/checkpoint_build.py -- <root proyek>`.

## Model Pickup Gulungan Benang (Bola Wol)

Pickup berupa bola wol merah muda yang dililit helai-helai benang dari berbagai arah, ditusuk jarum jahit perak
serong yang lubangnya berisi seutas benang oranye, dengan ekor benang yang menjuntai dan melingkar keriting.
Bentuknya bulat dan detailnya tersebar ke semua sisi, jadi tetap menarik saat diputar kode. Desain orisinal
untuk Untai.

```
Art/Blender/Pickup.blend                         sumber model (di luar Assets)
Art/Blender/scripts/pickup_build.py              skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/pickup_preview.png           render preview (tiga sudut putar)
Assets/Art/Thread/Pickup/Pickup.fbx              hasil ekspor untuk Unity
```

- **Ukuran:** bola sekitar 0,47 unit, 0,52 dengan helai terluar; jarum menonjol sampai 0,35 dari pusat dan ekor
  benang sampai 0,32 di bawah pusat. Sekitar 35 ribu segitiga.
- **Pivot dan skala:** pusat bola di origin, sama dengan pusat transform `ThreadPickup`. Root
  `ThreadPickup.prefab` tetap berskala 0,45 dengan `SphereCollider` trigger, jadi child `Model` diberi skala
  kebalikannya (1/0,45) agar tampil 1:1 dan collider tidak berubah.
- **Struktur:** statis, tanpa armature. `Ball` (inti, lilitan, ekor) dan `Needle` (jarum dan benang oranye) di
  bawah `Model`. Tidak ada bagian yang berganti warna; `ThreadPickup` tetap memutar pickup di sumbu Y dunia dan
  membuatnya naik-turun.
- **Pemasangan:** jalankan menu **Untai > Setup Pickup Model**. Menu ini mengatur impor FBX (statis, tanpa
  animasi, `bakeAxisConversion`), membuang renderer bola dan child `Ring` dari `ThreadPickup.prefab`, lalu
  memasang child `Model`. Collider trigger dan `ThreadPickup` tidak disentuh. Bila prefab belum ada, menu
  menjalankan `PrefabBuilder.BuildAssets` dulu. Aman diulang setelah ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/pickup_build.py -- <root proyek>`.

## Model Peti Tarik (Kotak Jahit Berpanel)

Peti tarik berupa kotak jahit berangka kayu walnut dengan panel kain berlapis (quilting 3 x 3) di keempat sisi,
jahitan silang oranye di titik temu alur, sudut kuningan, tutup papan datar, dan label kain. Di tengah depan ada
cincin tarik kuningan: di situlah benang pemain dikait saat menarik peti. Desain orisinal untuk Untai.

```
Art/Blender/Peti.blend                           sumber model (di luar Assets)
Art/Blender/scripts/peti_build.py                skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/peti_preview.png             render preview (idle, bisa dikait, serong)
Assets/Art/Level/Peti/Peti.fbx                   hasil ekspor untuk Unity
```

- **Ukuran:** tepat kubus 1,2 (`PullCrate.DefaultSize`), sudut kuningan dan kaki menonjol paling jauh 0,005.
  Sisi atas adalah tutup papan datar tepat di +0,6 dari pusat (1,2 dari dasar), jadi pemain bisa berdiri di
  atasnya. Hanya cincin tarik yang menonjol 0,04 ke arah kamera; kiri-kanan (arah tarikan) rata.
  Sekitar 18 ribu segitiga.
- **Pivot dan skala:** pivot di tengah kubus. Root `PullCrate.prefab` tetap berskala 1,2 dengan `BoxCollider`
  1 dan `Rigidbody` kinematic, jadi child `Model` diberi skala kebalikannya (1/1,2). Collider tidak berubah.
- **Struktur:** statis, tanpa armature. `Panels` (panel kain keempat sisi) dan `Frame` (rangka, tutup,
  kuningan, cincin, label, jahitan) di bawah `Model`.
- **Warna bisa dikait:** renderer `Panels` hanya berisi panel kain (satu slot material) dan menjadi
  `PullCrate.targetRenderer`, jadi `idleMaterial` (cokelat) dan `highlightMaterial` (kuning) mewarnai keempat
  panel. Rangka kayu gelap tetap netral sehingga kontras.
- **Pemasangan:** jalankan menu **Untai > Setup Peti Model**. Menu ini mengatur impor FBX (statis, tanpa animasi,
  `bakeAxisConversion`), membuang renderer kubus dari root `PullCrate.prefab`, memasang child `Model`, lalu
  mengarahkan `targetRenderer` ke `Panels` dan memasang `idleMaterial` di sana. Collider, `Rigidbody`, dan
  `PullCrate` tidak disentuh. Bila prefab belum ada, menu menjalankan `PrefabBuilder.BuildAssets` dulu. Aman
  diulang setelah ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/peti_build.py -- <root proyek>`.
  Skrip menolak model yang sisi atasnya tidak tepat di +0,6.

## Model Jebakan (Bantalan Jarum)

Jebakan berupa bantalan flanel merah memanjang di atas papan kayu, ditancapi 20 jarum jahit perak yang ujung
tajamnya menghadap ke atas dalam baris berselang-seling, beberapa masih berbenang oranye. Sisi bantalan berjahit
zig-zag krem dengan dua jahitan silang besar di depan sebagai tanda bahaya. Desain orisinal untuk Untai.

```
Art/Blender/Jebakan.blend                        sumber model (di luar Assets)
Art/Blender/scripts/jebakan_build.py             skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/jebakan_preview.png          render preview (depan, samping, serong)
Assets/Art/Level/Jebakan/Jebakan.fbx             hasil ekspor untuk Unity
```

- **Ukuran:** papan 1,0 x 1,8 (x dan kedalaman z), bantalan setinggi 0,17, ujung jarum tertinggi 0,58. Muat di
  trigger 1,1 x 0,6 x 2 (center y 0,3); skrip build menolak model yang keluar dari kotak itu. Jarum berselang-seling
  sehingga dari kamera samping terlihat sebagai deretan duri yang rapat. Sekitar 6 ribu segitiga.
- **Pivot:** di tanah, di tengah papan, sama dengan root `Trap`.
- **Struktur:** statis, tanpa armature. `Base` (papan, bantalan, jahitan) dan `Needles` (jarum dan benang) di
  bawah `Model`. Tidak ada bagian yang berganti warna.
- **Pemasangan:** jalankan menu **Untai > Setup Jebakan Model**. Menu ini mengatur impor FBX (statis, tanpa
  animasi, `bakeAxisConversion`), membuang ketiga kubus `Spike` dari `Trap.prefab`, lalu memasang child `Model`.
  Trigger dan `Trap` tidak disentuh. Aman diulang setelah ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/jebakan_build.py -- <root proyek>`.

## Model Goal (Gerbang Gulungan)

Goal berupa gerbang dari dua tiang tumpukan gulungan benang (krem, hijau sage, oranye) di atas alas kayu,
dengan palang kayu yang dililit benang oranye, untaian bendera flanel segitiga (koral, kuning, toska) di bawah
palang, dan medali kancing emas besar berjahit silang di puncak. Medali berputar pelan seperti hadiah yang menunggu.
Desain orisinal untuk Untai.

```
Art/Blender/Goal.blend                           sumber model (di luar Assets)
Art/Blender/scripts/goal_build.py                skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/goal_preview.png             render preview (depan, medali berputar, serong)
Assets/Art/Level/Goal/Goal.fbx                   hasil ekspor untuk Unity
```

- **Ukuran:** lebar 2,1 unit (palang), tinggi sekitar 3,3 sampai mata medali. Tiang berpusat di x ±0,8 seperti
  primitif lama; celah antar tiang sekitar 1,2 dan palang mulai di y 2,55, jadi pemain setinggi 2 lewat dengan
  leluasa. Kedalaman 0,5, jauh di dalam trigger 1,6 x 3 x 3. Sekitar 44 ribu segitiga.
- **Pivot:** di tanah, di tengah gerbang, sama dengan root `Goal`. Label "GOAL" (TextMesh) tetap di y 3,8, di
  atas medali.
- **Struktur:** statis, tanpa armature. `Gate` (tiang, palang, bendera) diam. `Medal` berpivot di pusat medali
  (y 2,98) dan kedua sisinya berhias, karena berputar.
- **`GoalVisual`:** komponen di root prefab yang memutar `Medal` di sumbu Y lokal (`spinSpeed`) dan
  menaikturunkannya sedikit (`bobHeight`, `bobSpeed`). Murni visual.
- **Pemasangan:** jalankan menu **Untai > Setup Goal Model**. Menu ini mengatur impor FBX (statis, tanpa
  animasi, `bakeAxisConversion`), membuang kubus `PostL`, `PostR`, dan `Top` dari `Goal.prefab`, memasang child
  `Model`, lalu menambahkan `GoalVisual`. Trigger, label, dan `Goal` tidak disentuh. Aman diulang setelah
  ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/goal_build.py -- <root proyek>`.

## Model Platform (Gulungan Kain)

Platform berupa kain yang digulung pada papan karton: kain berwarna tingkat (hijau sage, biru keabuan, ungu)
menutupi badan pilar dengan lapisan lipatan mendatar, ujung karton krem di kiri-kanan memisahkan platform yang
menempel, dan pita ukur kuning bergaris di tepi atas depan menandai garis pijakan. Platform yang lebar diberi
label kertas bertali oranye dan jarum pentul. Desain orisinal untuk Untai.

```
Art/Blender/Platform.blend                       sumber model (di luar Assets)
Art/Blender/scripts/platform_build.py            skrip yang membangun model, render preview, dan ekspor FBX
Art/Blender/preview/platform_preview.png         render preview (kamera game, close-up, serong atas)
Assets/Art/Level/Platform/Platform.fbx           hasil ekspor untuk Unity
```

- **Teknik 9-slice:** platform punya lebar 1,5 sampai 16 dan tinggi pilar 2 sampai 11, jadi model tidak bisa
  diskalakan begitu saja. `Body` dimodel pada ukuran acuan 4 x 4 x 3; `PlatformVisual.Resize` menggeser vertex
  sehingga tepi kiri-kanan 0,32, atas 0,45, dan bawah 0,15 tetap ukurannya, sedangkan bagian tengah direntang.
  Warna polos tidak tampak melar. Kedalaman mengikuti `PrefabLibrary.platformDepth`.
- **Detail yang disebar, tidak direntang:** `Fold` (lapisan kain, direntang di X saja, diulang ke bawah dengan
  jarak tak beraturan yang berulang), `TickMajor`/`TickMinor` (garis ukur setiap 0,25, selang-seling), `Tag`
  (lebar 2,5 ke atas, dekat tepi kiri), dan `Pin` (lebar 5 ke atas, dekat tepi kanan).
- **Mesh:** semua bagian digabung menjadi satu mesh dengan submesh per material, di-cache per ukuran dan dipakai
  bersama oleh platform yang ukurannya sama. Submesh 0 adalah kain, jadi `PlatformVisual.SetTier` tetap
  mengganti warna tingkat lewat `easyMaterial`, `mediumMaterial`, dan `hardMaterial`.
- **Collider:** root tidak lagi diskalakan. `Resize` memberi `BoxCollider` root ukuran platform, sehingga batas
  dunianya sama persis dengan kubus 1x1x1 berskala lama dan validasi BFS tidak berubah. Bila model belum
  dipasang (prefab lama atau fallback primitif), `ChunkBuilder` tetap menskalakan kubus seperti dulu.
- **Pivot:** di pusat kotak, sama dengan root `Platform`. Model acuan berisi sekitar 2 ribu segitiga.
- **Pemasangan:** jalankan menu **Untai > Setup Platform Model**. Menu ini mengatur impor FBX (statis,
  `bakeAxisConversion`, Read/Write menyala karena vertex dibaca saat runtime), membuang kubus di root
  `Platform.prefab`, membuat child `Model` (MeshFilter + MeshRenderer), lalu mengisi bagian model, matriks
  transform tiap bagian terhadap root FBX, dan urutan material di `PlatformVisual`. Matriks itu wajib karena
  ekspor Blender menaruh koreksi sumbu di rotasi objek, bukan di vertex. Aman diulang setelah ekspor ulang.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/platform_build.py -- <root proyek>`.
  Aturan susun di skrip (konstanta dan fungsi `layout`) harus tetap sama dengan `PlatformVisual.cs`.

## Polish Visual (Batch 1)

Suasana "meja jahit saat senja": latar biru tua yang memudar ke horizon abu hangat, matahari sore hangat,
dan karakter kayu yang menonjol di depan latar yang lebih dingin.

```
Assets/Scripts/Editor/VisualPolishSetup.cs   menu Untai > Setup Visual Polish dan Untai > Setup Post Processing
Assets/Art/Environment/T_SkyGradient.png     gradien latar per elevasi, dipakai skybox Panoramic
Assets/Art/Environment/M_SkyGradient.mat
Assets/Settings/VP_Untai.asset               profil post-processing Global Volume di Untai_Main
Assets/Art/Thread/T_Yarn.png                 tekstur wol berpilin lama (abu-abu, tanpa alpha)
Assets/Art/Thread/M_ThreadYarn.mat           dipasang ke ThreadRenderer.lineMaterial
```

Setup Visual Polish membangun `M_ThreadYarn` dari `T_Yarn` lalu langsung menjalankan **Untai > Setup Thread Polish**,
sehingga hasil akhirnya tetap material benang yang baru (lihat [Tampilan benang](#tampilan-benang)).

- **Pemasangan:** hentikan Play, lalu jalankan **Untai > Setup Visual Polish**. Aman diulang: tekstur,
  material, dan profil diperbarui, bukan diduplikasi. Scene `Untai_Main` dibuka dan disimpan otomatis.
- **Isi:** latar skybox gradien dan fog linear (mulai 28 unit, jadi level di jarak kamera ~17 tetap bersih),
  matahari hangat dengan bayangan lembut, ambient Trilight, dan benang wol. Di akhir, menu ini menjalankan
  seluruh langkah **Untai > Setup Post Processing** (lihat bagian [Post-processing](#post-processing)).
- **Benang:** `ThreadRenderer` memakai `LineTextureMode.Tile`; panjang satu pilinan diatur `twistLength`
  (default 0,25 unit). Warna wol dan status benang dari warna vertex (detail di [Tampilan benang](#tampilan-benang)).
- **Menyetel:** ubah angka di Inspector (`VP_Untai`, Directional Light, `PC_Renderer` > SSAO) untuk mencoba,
  lalu salin nilai yang cocok ke konstanta di `VisualPolishSetup.cs` agar tidak tertimpa saat menu diulang.

## Polish Visual (Batch 2): Latar Berlapis

Tiga lapisan dekorasi murni visual di belakang dan di depan bidang gameplay, sehingga kedalaman 2.5D terasa saat
pemain berlari. Semua model orisinal, low-poly, bermaterial polos, dan sengaja lebih redup dan dingin daripada
objek gameplay.

```
Art/Blender/Backdrop_{Far,Mid,Near}.blend            sumber model, satu .blend per lapisan
Art/Blender/scripts/backdrop_{far,mid,near}_build.py skrip build + preview + ekspor (helper backdrop_common.py)
Art/Blender/preview/backdrop_{far,mid,near}_preview.png
Assets/Art/Environment/Backdrop/*.fbx                satu FBX per potongan (origin di dasar, meter)
Assets/Art/Environment/Backdrop/Materials/           M_Backdrop_* (dibuat menu setup)
Assets/Prefabs/Backdrop/*.prefab                     satu prefab per potongan
Assets/Data/Resources/Untai/BackdropLibrary.asset    daftar prefab, bobot, rentang Z/skala/rotasi, angka penyetelan
Assets/Scripts/Data/BackdropLibrary.cs               ScriptableObject di atas (dirujuk PrefabLibrary.backdrop)
Assets/Scripts/Level/BackdropBuilder.cs              penyusun lapisan saat runtime (dipasang GameDirector)
Assets/Scripts/Editor/BackdropSetup.cs               menu Untai > Setup Backdrop
```

| Lapisan | Z dunia | Isi | Cara tersusun |
|---|---|---|---|
| Jauh | 38 | Ubin dinding wallpaper bergaris 12 x 48 m, jendela bercahaya, rak gulungan benang | Ubin di-pool dan digeser mengikuti kamera (parallax X 0,75, Y 0,85) |
| Tengah | 3 sampai 8 | Papan meja (ubin 12 m, permukaan y -4,5), gunting penjahit tertancap, kancing raksasa bersandar, gulungan rebah, bantalan jarum persegi, pita meteran | Disebar per chunk saat chunk dirakit, maksimal 3 per chunk |
| Depan | -6 sampai -10 | Jarum menggantung, ujung pita berpilin | Peluang 60% per chunk yang lolos aturan di bawah, maksimal 1 |

- **Pemasangan:** hentikan Play, lalu jalankan **Untai > Setup Backdrop**. Menu mengimpor FBX (statis, tanpa
  collider, Read/Write aktif untuk static batching), memetakan material FBX ke `M_Backdrop_*`, membuat prefab di
  `Assets/Prefabs/Backdrop`, membuat atau melengkapi `BackdropLibrary`, dan mengisi `PrefabLibrary.backdrop` bila kosong.
  Aman diulang: angka di Inspector dan prefab buatan sendiri di slot pustaka tidak ditimpa. Tanpa menu ini (pustaka
  atau slot kosong), `BackdropBuilder` memakai primitif berwarna redup sehingga game tetap jalan.
- **Deterministik dan terpisah dari gameplay:** acak dekorasi memakai `System.Random` dengan seed
  `ChunkAssembler.DeriveSeed(seed level, indeks chunk, salt)` (salt berbeda per lapisan), tidak pernah
  `UnityEngine.Random`. Urutan acak PCG, DDA, spawn musuh, dan validasi BFS tidak berubah. Seed yang sama menghasilkan
  dekorasi yang sama. Satu-satunya perubahan di `LevelBuilder` adalah event `ChunkBuilt` di akhir `Place`.
- **Pembersihan:** dekorasi tengah dan depan adalah anak `GeneratedLevel/Backdrop <indeks>`, jadi ikut terhapus saat
  level dibangun ulang (F7/F8, seed baru, level berikutnya). Ubin jauh dipakai ulang dan didekor ulang dari seed baru.
  Pratinjau F10 tidak diberi dekorasi tengah/depan.
- **Lebar lapisan jauh:** jumlah ubin dihitung dari jarak ke kamera (lebar pandang = 2 x jarak x tan(FOV/2) x aspek,
  sekitar 81 m pada jarak 55) ditambah tepi 6 m di kiri-kanan, jadi tepi dinding tidak pernah terlihat. Jendela tidak
  pernah berdampingan, sehingga hanya satu-dua yang tampak di layar.
- **Lapisan depan tidak menghalangi:** tidak pernah di chunk ayun (berjangkar, termasuk tutorial T0), dan posisi X-nya
  harus berjarak minimal `nearEnemyMargin` (4) dari rentang patroli dan jangkar musuh di chunk itu. Ngengat dihitung
  dari sarangnya ± `nearMothRadius` (9, sesuai tali terbangnya), bukan dari rentang selebar chunk. Karena itu objek
  depan memang jarang: paling sering di chunk awal S0, chunk gol G0, dan chunk datar tanpa musuh. Titik terendahnya
  dihitung dari kamera (offset, pitch, FOV) sehingga objek hanya mengisi sekitar seperlima atas layar, di atas garis
  pandang ke pemain (`nearScreenFraction`).
- **Blur dekat (opsi b, tanpa DoF Bokeh):** DoF Gaussian Batch 1 dipertahankan untuk latar jauh. Objek depan dibuat
  tampak lembut dengan material siluet `URP/Unlit` gelap yang 15% transparan, tanpa bayangan, dan bergerak cepat di layar
  karena dekat kamera. Bokeh tidak dipilih karena lebih mahal (beberapa pass dengan banyak sampel per piksel) dan butuh
  fokus yang tepat sekitar 17 unit: saat kamera menyesuaikan jarak atau pemain melompat, level bisa ikut kabur.
- **Render:** tanpa collider di semua dekorasi. Lapisan jauh dan depan tidak memberi bayangan (`ShadowCastingMode.Off`);
  lapisan tengah memberi dan menerima bayangan, tetapi matahari menyinari ke arah +Z sehingga bayangannya jatuh ke meja,
  bukan ke level. Dekorasi tengah per chunk digabung dengan `StaticBatchingUtility.Combine`; material memakai GPU
  instancing (di URP, SRP Batcher tetap yang utama). Jendela `M_Backdrop_Far_Glow` diberi emisi HDR agar tertangkap Bloom.
- **Keterbacaan:** siluet dekorasi sengaja dibedakan dari objek interaktif. Gunting tertutup bergagang abu-biru tanpa
  wajah (musuh Gunting terbuka, cokelat-oranye). Kancing lila keabuan bersandar miring tanpa jahitan oranye (Jangkar
  biru muda menghadap kamera). Gulungan rebah tanpa tiang (Checkpoint bertiang). Bantalan jarum persegi berkepala
  pipih (Penjaga bulat hijau berkepala bola).
- **Menyetel:** semua angka ada di `BackdropLibrary` (Inspector): Z, faktor parallax, peluang jendela/rak, jarak antar
  dekorasi, peluang dan tinggi objek depan, warna siluet. Warna material ada di tabel `Palette` di `BackdropSetup.cs`.
- **Ekspor ulang dari Blender:** jalankan
  `blender --background --factory-startup --python Art/Blender/scripts/backdrop_mid_build.py -- <root proyek>`
  (juga `backdrop_far_build.py` dan `backdrop_near_build.py`), lalu jalankan ulang **Untai > Setup Backdrop**.

## Post-processing

Suasana hangat dan lembut "meja jahit di sore hari". Semua langkah ada di menu **Untai > Setup Post Processing**
(`Assets/Scripts/Editor/VisualPolishSetup.cs`, semua angka berupa konstanta di bagian atas skrip).

- **Pemasangan:** hentikan Play, lalu jalankan menu. Aman diulang: profil, SSAO, kamera, dan Volume diperbarui, bukan
  diduplikasi. Scene `Untai_Main` dan `TitleScreen` dibuka, disetel, dan disimpan otomatis, lalu scene yang sedang
  terbuka dikembalikan. Menu ini tidak menyentuh prefab, chunk, atau skrip runtime. `SampleSceneProfile` (milik
  template URP) tidak dipakai lagi dan tidak diubah.
- **Profil `Assets/Settings/VP_Untai.asset`** (dipasang di Global Volume kedua scene):

  | Override | Nilai utama |
  |---|---|
  | Tonemapping | Neutral |
  | Color Adjustments | post exposure +0,2, contrast +10, saturation +10, color filter putih hangat (1; 0,97; 0,92) |
  | Bloom | threshold 1,1, intensity 0,4, scatter 0,6, high quality filtering, tint hangat |
  | Vignette | intensity 0,28, smoothness 0,4, warna cokelat tua (0,16; 0,09; 0,06) |
  | Split Toning | bayangan biru keunguan, highlight oranye hangat, balance 0 |
  | Shadows Midtones Highlights | bayangan sedikit kebiruan (0,95; 0,98; 1,07) |
  | Depth of Field | Gaussian, mulai 22,1, penuh 47,0, max radius 1 |
  | Film Grain | Thin1, intensity 0,08 (`FilmGrainEnabled = false` untuk mematikan) |

  Motion Blur, Chromatic Aberration, Lens Distortion, dan Panini tidak dipakai; bila pernah ditambahkan ke profil,
  menu membuangnya.
- **Neutral, bukan ACES:** ACES menambah kontras, menggelapkan midtone, dan menggeser hue (oranye kayu dan emas
  condong ke merah, kuning sorotan jadi terlalu jenuh). Digabung dengan contrast dan saturation +10, palet kain jadi
  berat. Neutral menjaga warna dasar model; kehangatan diatur sendiri lewat color filter dan split toning.
- **Depth of Field:** jarak dihitung dari `offset` dan `pitch` `SideFollowCamera` (dibaca dari komponennya, jadi ikut
  bila kamera disetel ulang). Kedalaman pandang bidang Z = (Z - offset.z) cos(pitch) + offset.y sin(pitch). Bidang
  main Z 0 berada di ~17,2 dan tetap tajam. Blur mulai di Z +5 (~22,1) dan penuh di Z +30 (~47,0), jadi dinding jauh
  Z 38 kabur penuh, sedangkan dekorasi tengah Z 3 sampai 8 hanya sedikit lembut di bagian belakangnya.
- **Bloom hanya untuk sorotan:** threshold sedikit di atas 1 karena knee lunak URP mulai sekitar setengah threshold,
  sehingga kayu yang tersorot matahari tidak ikut berpendar. Emisi HDR diberikan ke `M_AnchorHighlight` (muka kancing
  Jangkar terjangkau), `M_CheckpointActive` (lilitan Checkpoint aktif), `M_PullCrateHighlight` (panel Peti yang bisa
  dikait), `Goal-Goal_Gold` (badan medali Goal), dan `M_Goal` (Goal cadangan). Warna emisinya adalah warna dasar
  yang dinormalkan, dengan kanal terkuat 3 (Goal 2,5); warna dasar tidak diubah.
- **Keyword `_EMISSION`:** URP 17 hanya mempertahankan keyword ini bila flag GI material memuat emisi. Dengan flag
  `None`, Unity membuangnya saat material divalidasi ulang dan sorotan berhenti bersinar. Karena itu menu ini (dan
  `BackdropSetup` untuk jendela `M_Backdrop_Far_Glow`) memakai `RealtimeEmissive`, yang tidak berefek lain karena
  proyek tidak memakai realtime GI.
- **SSAO** di `PC_Renderer`: intensity 0,6, radius 0,3, sumber Depth Normals, normal dan sampel Medium, blur High
  (bilateral). Hasilnya bayangan kontak di celah platform dan di bawah kaki karakter.
- **Anti-aliasing:** SMAA High di kamera `Untai_Main` dan `TitleScreen`, dengan Render Post Processing, HDR, dan
  dithering menyala. MSAA di `PC_RPAsset` diturunkan dari 4x (Batch 1) ke 1 supaya tidak membayar dua kali; naikkan
  `PcMsaaSamples` bila tepi tipis masih berkedip. `TitleScreen` sebelumnya tidak punya kamera (hanya Canvas overlay),
  jadi menu membuat `Main Camera` berlatar hitam beserta Global Volume.
- **Verifikasi:** jalankan menu, buka `TitleScreen`, tekan Play, lalu masuk ke game. Bandingkan dengan sebelum menu
  dijalankan (atau matikan sementara Global Volume): sorotan Jangkar, Checkpoint aktif, Peti, dan medali Goal
  berpendar, platform biasa tidak; tepi layar menggelap cokelat; latar jauh kabur sedangkan pemain dan platform tetap
  tajam; ada bayangan kontak di celah platform.
- **Menyetel:** coba angka di Inspector (`VP_Untai`, `PC_Renderer` > SSAO), lalu salin nilai yang cocok ke konstanta
  di `VisualPolishSetup.cs` agar tidak tertimpa saat menu diulang.

## Material

Setiap material digolongkan ke satu bahan "alat jahit" agar kain terlihat lembut, kayu agak halus, dan logam
mengkilap. Warna dasar, emisi, dan shader (URP Lit) tidak diubah; hanya bahannya.

```
Assets/Scripts/Editor/MaterialPolishSetup.cs    menu Untai > Setup Material Polish, tabel bahan, generator normal map
Assets/Scripts/Editor/BoxUVPostprocessor.cs     UV kotak (meter) + tangent saat impor FBX statis
Assets/Scripts/Core/BoxUV.cs                    proyeksi UV bersama (juga dipakai PlatformVisual untuk mesh 9-slice)
Assets/Art/Textures/T_FabricWeave_N.png         anyaman polos 8 x 8 benang (dibuat menu, seamless 256 x 256)
Assets/Art/Textures/T_WoolFiber_N.png           serat wol halus
Assets/Art/Textures/T_Wood_N.png                serat kayu tipis
```

| Bahan | Smoothness | Metallic | Normal map | Normal Scale | Tiling per meter | Contoh |
|---|---|---|---|---|---|---|
| Kain / flanel | 0,12 | 0 | `T_FabricWeave_N` | 0,5 | 2 | platform kain (`M_Platform*`), badan Penjaga (`M_Enemy*`), Ngengat, bantalan Jebakan, panel Peti, bendera Goal, sepatu Gelendong |
| Wol / benang | 0,1 | 0 | `T_WoolFiber_N` | 0,45 | 3 | lilitan Gelendong, Pickup, lilitan Checkpoint (`M_Checkpoint*`), jahitan, antena dan kaki Ngengat |
| Kayu | 0,32 | 0 | `T_Wood_N` | 0,3 | 1,5 | kepala dan badan Gelendong, kancing Jangkar (`M_Anchor*`), gagang Gunting, rangka Peti, tiang Checkpoint |
| Logam | 0,65 | 0,9 | - | - | - | jarum, bilah Gunting, kuningan, bidal Penjaga, medali Goal |
| Kertas / cat matte | 0,05 | 0 | - | - | - | karton dan label platform, label Peti, tinta, pipi dan mulut Gelendong |
| Kilap (enamel, manik) | 0,72 | 0 | - | - | - | mata, kilau mata, kepala peniti |

Pemetaan lengkap nama material ke bahan ada di tabel `Table` di `MaterialPolishSetup.cs`. Material latar
(`M_Backdrop_*`, diatur `BackdropSetup`), langit, `M_ThreadYarn` (Particles/Unlit), dan `M_Thread` (Sprites) tidak
disentuh.

- **Pemasangan:** hentikan Play, lalu jalankan **Untai > Setup Material Polish**. Aman diulang. Menu ini:
  - membuat ketiga normal map dari kode (import type Normal map, wrap Repeat, mipmap; file hanya ditulis bila berubah);
  - mengekstrak material embedded `Gelendong.fbx`, `Penjaga.fbx`, dan `Platform.fbx` ke folder `Materials` di samping
    FBX (`Gelendong-M_Gel_*.mat`, `Penjaga-M_Penjaga_*.mat`, `Platform-Platform_*.mat`) lewat remap importer. Menu
    setup model tidak membuang remap, jadi aman dijalankan ulang;
  - mengimpor ulang FBX yang belum punya UV, lalu menjalankan **Setup Platform Model** bila slot material
    `PlatformVisual` masih menunjuk material embedded lama;
  - menyetel semua material sesuai tabel. Material yang belum ada di tabel dilaporkan sebagai peringatan di Console.
- **UV:** model Blender statis (Gunting, Ngengat, Jangkar, Checkpoint, Pickup, Peti, Jebakan, Goal, Platform)
  diekspor tanpa UV, padahal normal map butuh UV dan tangent. `BoxUVPostprocessor` memproyeksikan tiap segitiga ke
  bidang sumbu terdekat dalam satuan meter saat impor, jadi kerapatan pola sama di semua model. Gelendong dan Penjaga
  (ber-rig) memakai UV Blender sendiri; menu mengukur meter per satuan UV keduanya dan menskalakan tiling materialnya
  (termasuk `M_Enemy*`). Mesh platform disusun ulang saat runtime, jadi `PlatformVisual` menghitung UV dari posisi
  akhir agar anyaman tidak melar di platform panjang.
- **Warna runtime:** material Inspector (`PlatformVisual`, `EnemyBrain`, `Anchor`, `Checkpoint`, `PullCrate`) tetap
  dirujuk dan ikut disetel. Warna yang dibuat dari kode (aksi Ngengat, state Gunting, kedipan putih Penjaga, state
  Penjaga tanpa material) kini memakai `Prims.MatLike`, yaitu salinan material model dengan warna dasar lain,
  sehingga tetap terbaca sebagai flanel atau baja, bukan plastik.
- **Verifikasi:** jalankan menu, buka `Untai_Main`, tekan Play, lalu lihat dari jarak kamera normal: platform dan
  Penjaga matte dengan tekstur tenun halus (bukan kilap plastik), lilitan benang paling kusam, kayu sedikit memantul,
  jarum dan bilah Gunting mengkilap dengan pantulan langit. Ganti state musuh (dekati Penjaga, Ngengat, Gunting) dan
  pastikan warnanya berubah tanpa kembali mengkilap. Console harus bebas peringatan "belum ada di tabel".
- **Menyetel:** ubah angka di `Profiles` (smoothness, metallic, Normal Scale, tiling per meter) atau pindahkan nama
  material di `Table`, lalu jalankan menu lagi. Perubahan langsung di Inspector akan tertimpa saat menu diulang.

### Shading Toon dan Outline

```
Assets/Art/Shaders/SG_UntaiToon.shadergraph   Shader Graph URP Unlit + Custom Function (shader "Untai/SG_UntaiToon")
Assets/Art/Shaders/UntaiToonLighting.hlsl     pencahayaan toon: pita, bayangan URP, SSAO, specular, pantulan, rim
Assets/Art/Shaders/UntaiToonOutline.shader    outline inverted hull "Untai/Toon Outline"
Assets/Art/Shaders/M_ToonOutline.mat          dibuat menu
Assets/Scripts/Core/ToonOutline.cs            membuat renderer outline saat objek dibuat
Assets/Scripts/Editor/ToonShadingSetup.cs     menu Untai > Setup Toon Shading dan Untai > Revert Toon Shading
```

- **Shader toon:** 2 atau 3 pita cahaya dari main light dengan tepi lembut (`_ToonBands`, `_ToonSoftness`),
  menerima bayangan URP (keyword `_MAIN_LIGHT_SHADOWS`, `_MAIN_LIGHT_SHADOWS_CASCADE`, `_SHADOWS_SOFT`) dan SSAO,
  memberi bayangan lewat pass ShadowCaster, ambient dari probe dikali `_ShadowTint`, sorot berpita yang mengikuti
  Smoothness (kain hampir tanpa sorot, logam tegas), pantulan lingkungan untuk logam dan bahan kilap, rim hangat
  tipis (`_RimColor`, `_RimStrength`, `_RimWidth`), dan Emission HDR untuk Bloom. Input memakai nama URP Lit
  (`_BaseColor`, `_BaseMap`, `_BumpMap`, `_BumpScale`, `_Smoothness`, `_Metallic`, `_EmissionColor`), jadi material
  Fase A cukup diganti shader-nya, dan Setup Material Polish tetap bisa dijalankan ulang sesudahnya.
- **Outline: inverted hull lewat renderer kedua.** Komponen `ToonOutline` di root prefab membuat child `Outline` di
  setiap renderer model: mesh yang sama (untuk skinned mesh juga tulang yang sama) dengan `M_ToonOutline` di semua
  submesh. Shader menggeser sisi belakang mesh sepanjang normal di ruang layar, sehingga tebal garis konstan dalam
  piksel (2,2 px pada 1080p, ikut skala tinggi layar) dan berwarna cokelat tua. Alasan memilih cara ini:
  - Renderer Feature harus memilih objek lewat layer, padahal layer dipakai gameplay (raycast, collider).
  - Slot material tambahan hanya menggambar ulang submesh terakhir, padahal model Untai punya banyak submesh.
  - Renderer kedua tidak menyentuh material asli, jadi penukaran material saat runtime (warna state musuh, sorotan
    jangkar, checkpoint aktif, peti) tetap bekerja.

  Status `enabled` renderer asli disalin tiap frame, jadi kedipan pemain ikut menyembunyikan garisnya. Shader outline
  juga menulis depth (pass DepthOnly dan DepthNormals) supaya Depth of Field tidak mengaburkan garis. Outline
  dipasang di `Player`, `Enemy`, `Scissors`, `Moth`, `Anchor`, `ThreadPickup`, `Checkpoint`, `PullCrate`, `Goal`, dan
  `Trap`, tidak di platform dan latar.
- **Pemasangan:** jalankan **Setup Material Polish** dulu, lalu **Untai > Setup Toon Shading**. Aman diulang.
  Material latar (`M_Backdrop_*`) tetap URP Lit karena kabur oleh DoF. **Untai > Revert Toon Shading** mengembalikan
  material ke URP Lit dan melepas outline, untuk membandingkan sebelum dan sesudah.
- **Verifikasi:** jalankan menu, buka `Untai_Main`, tekan Play. Bayangan pada karakter dan platform tampak bertingkat
  (bukan gradasi halus), tepi karakter dan objek interaktif bergaris cokelat tua yang tebalnya sama di mana pun di
  layar, platform tanpa garis. Dekati musuh: warna state berganti tanpa garis hilang, dan saat pemain terkena damage
  garisnya ikut berkedip.
- **Menyetel:** konstanta di `ToonShadingSetup.cs` (pita, softness, warna bayangan, rim per bahan, warna dan tebal
  outline), lalu jalankan menu lagi.

## Mekanik Benang

- Benang terikat pada checkpoint aktif dan **terurai mengikuti jalur** yang benar-benar dilalui pemain.
  `ThreadController` mencatat jejak (titik baru tiap pemain berpindah sekitar 0,25 unit) pada buffer tetap;
  benang terpakai = panjang jejak + segmen terakhir ke pemain. Lompatan, panjatan, dan ayunan ikut
  menghabiskan benang.
- **Gulung balik:** berjalan mundur menyusuri jejak membuang titik jejak sehingga benang pulih bertahap.
- **Benang tegang:** bila benang habis, pemain tidak bisa maju tetapi tetap boleh mundur.
- Checkpoint baru atau respawn mengosongkan jejak. **Pickup gulungan** (bola merah muda) menambah panjang
  benang maksimum sebesar `pickupThreadBonus` (awal 4 unit); muncul 0 sampai 1 per chunk, lebih sering di chunk sulit.
- PCG memperkirakan panjang jalur sebagai jarak horizontal x `PathFactor` (1,6) sehingga jarak antar
  checkpoint selalu muat dalam benang.

### Peran benang dalam desain level

1. **Rintangan nyata.** Panjang benang default 36 (DDA 40 mudah sampai 32 sulit). Jarak checkpoint rata-rata
   sekitar 14 unit x `PathFactor` 1,6 = sekitar 22 unit jalur, jadi pemain memakai sekitar 56 sampai 70 persen
   benang di antara dua checkpoint. Checkpoint tetap mengisi penuh. Di bawah 20 persen bar benang berdenyut
   merah, benang di dunia menipis dan memerah, dan muncul teks **BENANG TEGANG** saat benang habis.
2. **Ayunan wajib.** Chunk W1 sampai W4 punya celah minimal 7 unit (lebih lebar dari `JumpDistance` 5,38 x 1,25)
   dengan jangkar 3,5 unit ke kanan dan 3,5 unit di atas titik pegang di tepi platform, sehingga tali 4,95 unit
   tetap terjangkau pada jangkauan jangkar tersulit (5,0). Validator menandai lompatan melintasi celah pada chunk
   ini sebagai tidak mungkin dan hanya menerima jalur yang memakai ayunan. Chunk pertama setelah S0 selalu
   **T0 (tutorial ayun)** dengan petunjuk di layar yang hilang setelah pemain berhasil menyeberang.
3. **Benang boros.** Chunk B1 dan B2 punya jalur bawah lewat lembah (turun lalu naik lagi) yang menghabiskan
   banyak benang, dibanding jalur atas yang pendek lewat ayunan.
4. **Tarik peti.** Chunk C1 punya tebing 2,7 unit (lebih tinggi dari lompatan 2,47). Pemain berjalan ke kaki
   tebing, mengait peti di belakangnya (Shift/J), menahan **S** untuk menarik peti, lalu memanjat peti.
   Validator menambahkan tinggi peti (1,2) ke tinggi lompat efektif hanya pada chunk berpeti.
5. **Pickup di rute berisiko.** Pickup diletakkan di dekat titik terendah busur ayunan atau di atas celah,
   bukan di jalur aman.

### Tampilan benang

Benang wol (inti 0,12) bergradasi dari titik tambat ke pemain dan dihaluskan dengan Catmull-Rom, lalu disampel
ulang dengan jarak merata (`resampleSpacing` 0,1) supaya kunci gradien, kurva lebar, dan getaran per titik jatuh
tepat di tempatnya. Titik jejak yang dicatat saat pemain di tanah digambar sedikit di atas permukaan. Segmen kendur
ke pemain menggantung sesuai sisa benang, garis kait ke jangkar atau peti hampir lurus, dan ada simpul kecil di
checkpoint.

```
Assets/Scripts/Thread/ThreadRenderer.cs        render, status, efek gigitan dan potongan (field [Tooltip] di Inspector)
Assets/Scripts/Editor/ThreadPolishSetup.cs     menu Untai > Setup Thread Polish
Assets/Art/Thread/T_YarnTwist.png              pilinan RGBA: inti 75% (dua helai, tepi gelap) + bulu di kanal alpha
Assets/Art/Thread/T_YarnTwist_N.png            normal map serat dari tinggi helai
Assets/Art/Thread/T_WoolFiberFx.png            sprite serat wol keriting untuk partikel
Assets/Art/Thread/M_ThreadYarn.mat             URP Particles/Simple Lit, alpha clip 0,5, normal map
Assets/Art/Thread/M_ThreadYarnOutline.mat      URP Particles/Unlit opaque polos (garis outline)
Assets/Art/Thread/M_ThreadFiberFx.mat          URP Particles/Unlit transparan (partikel serat)
```

- **Material:** garis utama memakai tekstur pilinan dengan bulu berupa alpha clip, jadi tetap opaque dan menulis
  depth (Depth of Field tidak mengaburkannya). Lebarnya `width x fuzzWidthScale` (1,33) agar inti tetap 0,12 dan
  bulu mencuat di tepi. Normal map serat aktif karena shader Simple Lit dan `generateLightingData` di LineRenderer.
  Bila lighting scene terasa menggelapkan benang, set `UseLitYarn = false` di `ThreadPolishSetup.cs` (kembali ke
  Unlit tanpa normal map; bayangan helai tetap terlukis di tekstur).
- **Terbaca di latar terang dan gelap:** tepi helai di tekstur lebih gelap, dan garis kedua `ThreadOutline` di
  belakang benang (tebal `outlineWidth` 0,022 per sisi, warna `outlineColor` cokelat tua 0,24/0,14/0,08) meniru
  outline inverted hull karakter (`M_ToonOutline`). LineRenderer tidak punya mesh tertutup, jadi outline dibuat
  sebagai garis sendiri, bukan lewat `ToonOutline`.
- **Status lewat warna dan bentuk** (di atas gradasi `woolColorTether` -> `woolColor`):
  - **Normal:** wol oranye hangat.
  - **Menipis** (sisa di bawah `lowThreshold` 20%): separuh pertama memucat ke `paleColor`, separuh kedua memerah ke
    `tautColor`; benang menipis sampai `lowMinWidth` dan berdenyut lebar (`pulseWidth`) serta warna (`pulseColor`)
    dengan frekuensi naik dari `pulseMinHz` 1,2 ke `pulseMaxHz` 3,2 Hz.
  - **Tegang** (`IsTaut`): titik-titik sepanjang `tautShakeLength` 1,6 unit dekat pemain bergetar sinus kecil
    (`tautShakeAmplitude` 0,03, `tautShakeHz` 13); ujung di pemain tetap menempel.
  - **Terkait** (ayun di jangkar atau tarik peti): garis kait dicampur `hookColor` dan `hookWidthScale` 1,3 kali lebih
    tebal, sehingga jelas terpasang.
- **Gigitan Ngengat:** `MothBrain.Bite()` memicu `AIEvents.ThreadBittenAt(posisi, panjang)` (versi berposisi dari
  `ThreadBitten`; `ThreadRenderer` tidak mengenal `MothBrain`). Di titik benang terdekat: semburan `biteFiberCount`
  serat, kilat putih selama `biteFlashDuration` 0,15 detik (sejauh `biteFlashRadius` di sepanjang benang), lalu benang
  tersentak ke arah ngengat dan memantul teredam selama `biteJerkDuration` 0,3 detik.
- **Potongan Gunting:** `ScissorsBrain.Cut()` memicu `AIEvents.ThreadCutAt(posisi bilah)` setelah `ThreadCut`. Karena
  ayunan sudah dilepas sebelum event, geometri garis kait diambil dari frame sebelumnya. Garis dipotong di titik
  terdekat bilah menjadi dua potongan dari pool (`cutPiecePoolSize` 4 LineRenderer, verlet sederhana): sisi jangkar
  tetap tertambat lalu ujungnya memantul balik dan menjuntai, sisi pemain terlempar melengkung lalu jatuh. Keduanya
  jatuh selama `cutFallTime` 0,4 detik lalu memudar dan menipis selama `cutFadeTime` 0,2 detik, plus serpihan
  `cutFiberCount` serat di titik potong.
- **Partikel serat:** satu ParticleSystem (`maxFxParticles` 48) dengan sprite `T_WoolFiberFx`, dipancarkan manual
  lewat `Emit` saat mengait, melepas, digigit, dan dipotong; serat melambat, berputar, lalu memudar.
- **Tanpa alokasi per frame:** buffer titik, gradien (8 kunci tetap), kurva lebar, dan pool potongan dibuat sekali di
  `Awake`.
- **Pemasangan:** hentikan Play, lalu jalankan **Untai > Setup Thread Polish**. Aman diulang: tekstur ditulis ulang
  deterministik, material diperbarui di tempat, dan field `lineMaterial`, `outlineMaterial`, `fiberMaterial` di
  `Player.prefab` hanya diisi bila masih kosong (nilai lain di prefab tidak disentuh).
- **Menyetel:** semua angka di atas adalah field `ThreadRenderer` di Inspector `Player.prefab`; bentuk tekstur di
  konstanta `ThreadPolishSetup.cs` (porsi inti, peluang dan kemiringan bulu, kekuatan normal map).

## Game AI

Semua musuh membaca `AIProfile`, yaitu profil perilaku yang diturunkan dari `aggression` hasil DDA.
DDA tidak hanya mengubah angka (jarak deteksi, kecepatan, jeda serangan), tetapi juga menyalakan atau mematikan perilaku:

| Perilaku | Mudah (agresi 0) | Sulit (agresi 1) |
|---|---|---|
| Penjaga mundur setelah menyerang | 75% | 5% |
| Alert kelompok (panggil rekan) | tidak (mulai agresi 0,4) | ya, jangkauan 16 |
| Rekan yang dipanggil | memeriksa lokasi | mengapit dari sisi lain (mulai agresi 0,7) |
| Penjaga mendengar getaran benang | tidak (mulai agresi 0,35) | ya, jangkauan 9 |
| Penjaga memprediksi arah pemain | tidak (mulai agresi 0,6) | ya, 0,5 detik ke depan |
| Lama Penjaga memeriksa posisi terakhir | 1,2 detik | 4 detik |
| Ngengat berani / takut | x0,55 / x1,2 | x1,1 / x0,35 |
| Ngengat mengincar benang saat pemain berayun | tidak (mulai agresi 0,5) | ya |
| Gigitan Ngengat / batas bawah benang | 1,5 / 85% | 3 / 70% |
| Ngengat menghindar saat disergap | tidak | ya (mulai agresi 0,6) |
| Peluang Ngengat muncul per titik spawn | 25% | 70% |
| Gunting di awal | berpatroli di atas jangkar | menunggu di samping jangkar (ambush, mulai agresi 0,5) |
| Gunting membaca jangkar yang dibidik pemain | tidak | ya (mulai agresi 0,7) |
| Ancang-ancang / jeda Gunting | 1,2 / 6 detik | 0,45 / 2,5 detik |
| Peluang Gunting menjaga satu jangkar | 20% | 75% |

### Penjaga (HFSM)

`EnemyBrain` memakai tiga kelompok state:

- **Tenang:** Patrol (bolak-balik di platform), Return (kembali ke pos).
- **Waspada:** Investigate, yaitu berjalan ke posisi terakhir pemain (memory) lalu menoleh kiri-kanan.
- **Tempur:** Chase, Flank (mengapit atas panggilan rekan), Attack (ancang-ancang berkedip lalu menerjang),
  Retreat (menjauh sambil menghadap pemain; melawan bila terpojok).

Taktik kelompok: Penjaga yang melihat pemain memanggil Penjaga lain dalam jangkauan alert (jeda 3 detik per enemy,
tidak berantai). Penerima yang sedang bertempur mengabaikannya. Pada difficulty sedang penerima memeriksa lokasi
yang dilaporkan (Investigate); pada difficulty tinggi penerima menuju sisi pemain yang berlawanan dari pemanggil
(Flank, warna toska), lalu menyerang bila pemain terjepit. Setiap alert memunculkan pesan di layar.

Perception: penglihatan jauh ke arah hadap dan pendek ke belakang (40%) yang harus lolos **Line of Sight**, serta
pendengaran getaran benang saat pemain berayun atau benangnya tegang (suara tidak butuh Line of Sight). Urutan uji
penglihatan: tinggi dan area platform, jarak sesuai arah pandang, lalu raycast dari mata Penjaga ke pemain
(`Perception2D`). Pilar platform dan peti tarik menghalangi, jadi pemain bisa bersembunyi di balik peti atau di
platform yang lebih tinggi. HUD debug menampilkan `lihat YA / TERHALANG / tidak` untuk tiap Penjaga.
Setelah menyerang, Penjaga memilih mundur atau terus menekan berdasarkan
peluang dari profil DDA. Label di atas kepala dan HUD debug menampilkan state beserta alasan keputusannya
(misal "kehilangan jejak, cek posisi terakhir").

### Ngengat (Utility AI)

`MothBrain` terbang di sekitar sarang di atas platform dan tidak menyerang pemain. Ngengat menggigit benang
sehingga panjang benang maksimum berkurang sampai checkpoint berikutnya. Setiap 0,15 detik empat aksi dinilai:

- **Wander:** skor tetap 0,2.
- **Makan benang:** lapar x kedekatan titik benang x keberanian, ditambah bonus bila benang bergetar (saat sulit).
  Hanya benang yang berjarak 1,5 sampai 6 unit dari pemain yang diincar, jadi Ngengat tidak menggigit dari
  belakang setelah pemain lewat.
- **Kabur:** kedekatan pemain x rasa takut; maksimal setelah menggigit, atau saat pemain menyergapnya
  (menghindar, mulai agresi 0,6).
- **Pulang:** naik bila terlalu jauh dari sarang.

Aksi dengan skor tertinggi dipilih, dengan bonus 0,08 untuk aksi yang sedang berjalan agar tidak berganti-ganti.
Gigitan dibatasi agar panjang benang tidak turun di bawah batas dari profil, sehingga jarak checkpoint hasil PCG tetap
bisa ditempuh. HUD debug menampilkan skor keempat aksi untuk Ngengat terdekat. Setiap gigitan memicu
`AIEvents.ThreadBitten` yang bisa dibaca DDA.

**Gerak Ngengat** dipisah dari keputusan: aksi terpilih hanya menentukan titik tujuan, lalu dua lapis berikut
menggerakkannya.

1. **Navigation (A\*)**: `NavGrid2D` membagi bidang XY menjadi sel 0,5 unit. Sel terhalang bila menyentuh pilar
   platform atau peti (ditambah jarak aman 0,15). Status sel ditanyakan ke physics saat pertama dibutuhkan, disimpan
   1,5 detik (agar peti yang ditarik ikut terbaca), dan dikosongkan saat level dibangun ulang. A\* memakai 8 arah,
   heuristik octile, `f(n) = g(n) + h(n)`, diagonal tidak memotong sudut, lalu jalur dirapikan dengan string pulling.
   Bila tujuan langsung terlihat, A\* tidak dijalankan; bila tujuan di dalam pilar, dipakai sel bebas terdekat; bila
   batas 1200 node habis, Ngengat mengikuti jalur parsial ke node terdekat dengan tujuan. Jalur dicari ulang tiap
   0,3 detik atau saat tujuan bergeser lebih dari 0,75 unit.
2. **Steering**: `Steering2D` memberi gaya Seek ke waypoint antara, Arrive (melambat dalam 1,2 unit) ke waypoint
   terakhir, dan Separation dari Ngengat lain (radius 1,4, bobot 1,5). Gaya dibatasi `maxForce`, jadi Ngengat
   berbelok dan mengerem dengan inersia. Langkah yang akan masuk sel terhalang digeser sepanjang dinding.

HUD debug menampilkan hasil A\* terakhir (`langsung`, atau jumlah node dan waypoint, `parsial` bila terpotong) dan
kecepatan Ngengat terdekat.

**Melawan Ngengat:** sentuh atau lompat ke Ngengat untuk menjatuhkannya (KO). Ngengat jatuh berputar lalu hilang
sampai level dibangun ulang, dan benang yang dicurinya sejak checkpoint terakhir dikembalikan. Saat sulit, Ngengat
menghindar bila pemain bergerak cepat ke arahnya dari jarak 2,5 unit, jadi pemain perlu menunggu Ngengat lengah,
misalnya saat sedang menuju benang. Setiap KO memicu `AIEvents.MothDefeated`.

### Gunting (FSM + perception + memory)

`ScissorsBrain` menjaga satu jangkar dan memutus benang saat pemain berayun. Gunting tidak memberi damage:
benang yang diputus membuat pemain terlepas dari jangkar, sehingga bisa jatuh ke celah. Spawner memasang Gunting
pada jangkar baru hasil PCG (kecuali chunk tutorial ayun).

- **Patrol / Ambush:** berpatroli di atas jangkar, atau pada difficulty tinggi diam menunggu di samping jangkar.
- **Stalk:** pemain terlihat (dalam jarak deteksi dan lolos Line of Sight); Gunting condong ke posisi terakhir
  pemain. Saat sulit, Gunting membaca jangkar yang
  sedang dibidik pemain (jangkar tersorot) dan pindah lebih dulu ke posisi ambush.
- **Strike:** pemain berayun di wilayahnya (radius 6). Gunting terbang ke tengah tali, ancang-ancang dengan bilah
  terbuka lebar dan berkedip putih-merah, lalu memotong bila tali masih terjangkau.
- **Recover:** kembali ke pos selama jeda. **Stunned:** pemain yang tidak sedang berayun menyentuh Gunting
  (menendang), sehingga Gunting jatuh berputar selama 3 detik.

Memory: Gunting menghitung berapa kali pemain berayun di wilayahnya. Setelah sekali, Gunting menunggu di jangkar
(ambush) walau difficulty rendah, jadi percobaan ulang setelah jatuh terasa berbeda.

Cara lolos: lepas ayunan (lepas Shift/J atau Space) sebelum ancang-ancang selesai, berayun cepat agar tali
bergerak keluar jangkauan potong, atau tendang Gunting sebelum mengait jangkar. Untuk pengujian, centang
`forceScissors` pada komponen `EnemySpawner` di `GameDirector` lalu tekan F6. Setiap potongan memicu
`AIEvents.ThreadCut`.

### Garis Debug AI

Gizmos hanya terlihat di Scene view, jadi `AIDebugLines` menggambar garis yang sama di Game view selama HUD debug
tampil (F1). Garis digambar di atas semua objek:

| Warna | Arti |
|---|---|
| Hijau | Line of Sight Penjaga/Gunting ke pemain, pemain terlihat |
| Merah | Line of Sight terhalang, garis berhenti di titik tabrakan |
| Cyan (oranye bila parsial) | Jalur A\* Ngengat; kotak = waypoint yang sedang dituju |
| Kuning | Vektor kecepatan hasil steering Ngengat |

## Game Feel

Setiap aksi pemain diberi umpan balik visual supaya terasa berbobot dan terbaca. Semuanya murni presentasi:
kecepatan, lompat, damage, AI, PCG, dan DDA tidak berubah. Komponen dipasang otomatis oleh `GameDirector` saat Play
(scene dan prefab tidak diubah), berhenti berlangganan event di `OnDisable`, dan dibersihkan saat respawn, level
baru, serta kembali ke Title Screen.

```
Assets/Scripts/Fx/GameFeel.cs             toggle reduceMotion, trauma shake dari event, hitstop
Assets/Scripts/Fx/VfxDirector.cs          pool ParticleSystem (dibuat sekali) dan kedip putih damage
Assets/Scripts/Fx/BlobShadow.cs           bayangan bulat penanda titik pendaratan
Assets/Scripts/Fx/FxTextures.cs           tekstur partikel prosedural (dipakai menu dan fallback runtime)
Assets/Scripts/CameraRig/CameraJuice.cs   screen shake (offset visual) dan zoom saat berayun
Assets/Scripts/Player/PlayerSquash.cs     squash and stretch lewat skala tulang Spool
Assets/Scripts/Editor/GameFeelSetup.cs    menu Untai > Setup Game Feel FX
Assets/Art/Fx/                            T_FxPuff, T_FxSparkle, T_FxSoftDot, T_FxThreadBit, T_FxShadow + material M_Fx*
Assets/Data/Resources/Untai/FxLibrary.asset   material yang dipakai VfxDirector dan BlobShadow
```

- **Event baru (notifikasi saja):** `PlayerMotor.Jumped`, `PlayerMotor.Landed(kecepatan jatuh)`,
  `ThreadSwing.Released(denganDorongan)`, dan `GameEvents.ThreadPickedUp(posisi, bonus)`. Fisika gerak tidak berubah.
- **Efek partikel** (`VfxDirector`, satu ParticleSystem per jenis efek, dipancarkan lewat `Emit` tanpa alokasi):
  - Mendarat: kepulan debu kapas, jumlah dan ukuran naik dari `minLandSpeed` 3 ke `maxLandSpeed` 22. Lompat:
    `jumpPuffCount` kepulan kecil di kaki.
  - Kena damage: `damageFiberCount` serat wol warna benang beterbangan dan model berkedip putih selama
    `flashDuration` 0,12 detik (emisi lewat MaterialPropertyBlock; hull outline tidak ikut).
  - Pickup benang: kilau bintang additive (ikut Bloom) dan potongan benang merah muda yang naik berpilin (pool 3 sistem
    spiral bergilir).
  - Checkpoint aktif: `checkpointConfetti` potongan benang aneka warna (`confettiPalette`). Goal: `goalConfetti` 80
    dengan lontaran `goalConfettiSpeed` 1,4 kali.
  - Lepas ayunan dengan Space: garis angin tipis (stretched billboard) selama `streakDuration` 0,28 detik.
  - Ambient: satu sistem debu melayang ringan yang mengikuti kamera (`ambientDust`, maks 80 partikel).
- **Screen shake** (`CameraJuice`): trauma 0..1, getaran = trauma kuadrat x `maxShakeOffset`/`maxShakeRoll` dengan noise
  Perlin, berkurang `traumaDecay` per detik. Pemicu di `GameFeel`: damage 0,45, mati 0,6 (kecuali mati simulasi F2),
  benang diputus 0,35, digigit 0,12, mendarat keras (kecepatan jatuh di atas `hardLandSpeed` 15) hingga 0,3. Shake
  hanya ditambahkan ke posisi akhir kamera; posisi follow `SideFollowCamera` disimpan terpisah, jadi dead zone dan
  look-ahead tidak terganggu.
- **Zoom ayun:** FOV turun `swingFovDelta` 3 derajat selama berayun lalu kembali dengan SmoothDamp.
- **Hitstop:** saat kena serangan, `Time.timeScale` dikali `hitstopTimeScale` 0,05 selama `hitstopDuration` 0,065
  detik waktu nyata. Tidak dimulai saat pause (timeScale 0), tidak pernah menulis 0, menyimpan dan mengembalikan nilai
  sebelumnya, dan bila selesai ketika Esc/F10 sedang terbuka, pemulihan ditunda sampai pause ditutup.
- **Squash and stretch:** pegas teredam pada skala tulang `Spool` (memanjang saat lompat dan jatuh cepat, memipih
  saat mendarat, volume dijaga). Dijalankan setelah Animator dan dikalikan ke skala hasil animasi, jadi klip Land
  tetap terlihat. Sumbu tegak tulang dicari otomatis; tanpa tulang Spool dipakai root model, collider tidak disentuh.
- **Bayangan pendaratan:** raycast ke bawah mencari permukaan, lalu elips gelap lembut menghadap kamera diletakkan di
  tepi atas depan permukaan itu tepat di bawah pemain (kamera hampir sejajar dengan permukaan atas platform, jadi
  bayangan yang rebah di atasnya tidak akan terlihat). Elips mengecil ke `minSizeScale` dan memudar sampai
  `maxHeight` 9 unit; saat menapak dibuat lebih tipis (`groundedAlphaScale`). Dirender sebagai satu partikel.
- **Reduce motion:** centang `reduceMotion` pada komponen `GameFeel` (di objek `GameDirector` saat Play) untuk
  mematikan screen shake dan hitstop. Efek partikel, zoom ayun, dan squash tetap jalan; masing-masing punya pengali
  intensitas sendiri (`CameraJuice.shakeIntensity`, `PlayerSquash.intensity`).
- **Pemasangan:** hentikan Play, lalu jalankan **Untai > Setup Game Feel FX**. Aman diulang: tekstur ditulis ulang
  deterministik, material diperbarui di tempat, dan slot `FxLibrary` hanya diisi bila masih kosong (slot `fiber`
  memakai `M_ThreadFiberFx` dari Setup Thread Polish). Tanpa menu ini game tetap jalan dengan tekstur yang sama
  dibuat di memori (fallback); aset dibutuhkan untuk build agar shader partikel ikut terbawa.
- **Menyetel:** semua angka adalah field `[Tooltip]` di Inspector `GameFeel`, `VfxDirector` (objek `GameDirector`),
  `CameraJuice` (Main Camera), serta `PlayerSquash` dan `BlobShadow` (Player) saat Play. Untuk nilai tetap, tambahkan
  komponen tersebut ke scene/prefab lebih dulu; GameDirector hanya menambah komponen yang belum ada.

## Audio
Musik, ambience, dan 44 SFX bertema kerajinan jahit (kayu, kain, wol, kancing). Daftar kebutuhan dan titik
pemicunya ada di [docs/AUDIO_LIST.md](docs/AUDIO_LIST.md), sumber dan lisensinya di
[docs/AUDIO_CREDITS.md](docs/AUDIO_CREDITS.md).

- **Pemasangan:** tidak ada langkah manual. `AudioDirector` (`Assets/Scripts/Audio/`) dibuat otomatis saat game mulai,
  bertahan antar scene, dan dihubungkan ke pemain oleh `GameDirector`. Klip dimuat dari
  `Assets/Data/Resources/Untai/Audio/Sfx` dan `.../Music`; akhiran `_01`, `_02`, ... adalah varian yang dipilih acak.
  Import settings diterapkan `AudioImportSettings` (SFX Decompress On Load, musik Streaming).
- **Loudness:** semua file sudah dinormalisasi sebelum masuk proyek, dengan target per peran (momen penting -14,
  aksi inti -17, detail kecil -21, loop -24, UI -20/-23 LUFS; musik -21, jingle -18, ambience -34 LUFS) dan
  true peak di bawah -1 dBFS. Volume di `AudioDirector` hanya keseimbangan antarkategori.
- **Musik:** Title Screen memutar `bgm_title`. Gameplay memutar `bgm_level_calm` dan crossfade ke `bgm_level_tense`
  saat Penjaga mengejar di dekat pemain atau pada chunk fase Puncak kurva ketegangan (minimal 8 detik per suasana).
  Goal memutar jingle menang di bawah layar Level Selesai; jingle memudar saat tombol dipilih. Kematian memutar
  sengatan pendek 3 detik dari Icy Game Over yang memudar begitu pemain bergerak lagi (tanpa layar game over).
  Jingle juga otomatis memudar setiap level baru dirakit dan setiap pindah scene, jadi tidak pernah terbawa ke
  gameplay.
  Menu pause meredam musik dengan low-pass dan menghentikan sementara SFX dunia.
- **Suara 3D:** suara musuh, jangkar, jebakan, dan goal memakai spatial blend 0,7 dengan listener di bidang
  permainan (z = 0) yang mengikuti kamera, sehingga panning kiri-kanan terasa tanpa jarak kamera meredam suara.
  Loop yang menempel di objek (kepak Ngengat, kilau goal) memakai 3D penuh dan jangkauan pendek; kepak hanya
  terdengar dari 2 Ngengat terdekat. Seruan Penjaga mulai mengejar dibatasi satu per 10 detik untuk semua Penjaga,
  karena Penjaga saling memberi alarm dan bisa mengejar bersamaan.
- **Menyetel:** volume master/musik/SFX/UI/ambience dan parameter musik adalah field di Inspector objek
  `AudioDirector` (DontDestroyOnLoad) saat Play.
- **Kredit wajib:** "House In a Forest (Loop)" oleh HorrorPen (CC BY 3.0) dan "The Castle Mice (Looping)" oleh
  Eric Matyas, soundimage.org (CC BY 4.0). Sisanya CC0.

## UI dan HUD

Seluruh UI bertema kerajinan jahit dan memakai satu sumber gaya: panel flanel cokelat tua bersudut bulat dengan tepi
jahitan putus-putus dan bayangan lembut, tombol linen krem yang berubah menjadi wol oranye saat dipilih (dengan jarum
kecil yang bergoyang), dan aksen benang oranye. Semua Canvas memakai Screen Space Overlay dengan CanvasScaler
1920x1080 match 0,5, jadi tetap terbaca dari 1280x720 sampai 2560x1440 dan di rasio 16:10.

```
Assets/Scripts/UI/UiTheme.cs          ScriptableObject gaya: warna, ukuran, spasi, huruf, durasi animasi, font, sprite, prefab
Assets/Scripts/UI/UiSprites.cs        sprite 9-slice prosedural (panel, jahitan, bayangan, kancing, gulungan, bar wol, jarum)
Assets/Scripts/UI/UiBuilder.cs        pembangun Canvas HUD, menu pause, dan transisi (dipakai menu editor dan fallback runtime)
Assets/Scripts/UI/PlayerHud.cs        HUD pemain uGUI
Assets/Scripts/UI/LifeButton.cs       satu nyawa sebagai kancing (retak lalu jatuh saat hilang)
Assets/Scripts/UI/PauseMenuView.cs    tampilan menu pause (logika jeda tetap di Core/PauseMenu.cs)
Assets/Scripts/UI/LevelCompleteView.cs tampilan layar Level Selesai (alurnya di Core/LevelCompleteMenu.cs)
Assets/Scripts/UI/ScreenFader.cs      transisi layar kain gelap (bertahan antar scene)
Assets/Scripts/UI/UiButtonFx.cs       animasi tombol terpilih/disorot (waktu tak berskala)
Assets/Scripts/UI/TitleScreenView.cs  seleksi awal dan animasi hiasan Title Screen
Assets/Scripts/UI/TitleGelendong.cs   Gelendong idle di Title Screen
Assets/Scripts/Debug/DebugGui.cs      gaya panel IMGUI untuk HUD debug, legenda tombol demo, dan F10
Assets/Scripts/Editor/UiSetup.cs      menu Untai > Setup UI
Assets/Scripts/Editor/UiFontSetup.cs  menu Untai > Setup UI Font
Assets/Scripts/Editor/TitleScreenSetup.cs  tata letak dan diorama Title Screen (dipanggil Setup UI)
Assets/Art/UI/                        T_Ui*.png (sprite) dan M_UiTitleText.mat (material judul)
Assets/Prefabs/UI/                    UI_GameHud, UI_PauseMenu, UI_ScreenFader
Assets/Data/Resources/Untai/UiTheme.asset   tema aktif yang dimuat saat runtime
```

**HUD pemain** (`PlayerHud`, selalu tampil; F1 hanya menyembunyikan HUD debug):

- **Nyawa** sebagai kancing baju berwarna (oranye, sage, biru, ungu, berulang) di panel kiri bawah, di atas soket
  jahitan putus-putus. Kancing yang hilang berkedip putih, retak, lalu jatuh berputar dan memudar selama
  `lostHeartBlinkTime`; kancing yang kembali (respawn, level baru) muncul dengan efek pop.
- **Benang**: gulungan kayu yang lilitan wolnya menyusut bersama bar wol berpilin. Di bawah `lowThreadRatio` warnanya
  memucat lalu memerah dan berdenyut (makin cepat saat makin habis) dan bingkai bar menyala merah. Angka sisa benang
  kecil di samping bar.
- **Level dan seed** di label kanan bawah, bersama petunjuk **Esc** untuk menu.
- **Umpan balik**: vignette merah saat terkena damage (`flashDuration`, `flashAlpha`), pesan "Kembali ke checkpoint"
  dengan fade (`respawnMessageTime`), banner pesan `GameDirector.Flash` (level baru, goal, tombol demo), chip
  **BENANG TEGANG**, dan petunjuk tutorial ayun.
- Field Inspector lama dipertahankan dengan nama yang sama; ukuran (`heartSize`, `heartGap`, `barWidth`, `barHeight`)
  kini dalam unit referensi 1920x1080, bukan pixel layar.
- Tanpa alokasi per frame: teks hanya diubah saat nilainya berubah (angka benang lewat `TMP_Text.SetText` berformat),
  fade lewat CanvasGroup, dan elemen yang tak terlihat dinonaktifkan.
- `GameDirector` memakai `PlayerHud` yang ada di scene, jika tidak menginstansiasi `UI_GameHud` dari `UiTheme`, atau
  membangunnya dari kode bila prefab belum dibuat. Fallback OnGUI lama sudah dihapus.

**Menu pause** (`PauseMenu` + `PauseMenuView`): Esc atau Start membuka panel "Jeda" dengan empat tombol (Lanjutkan,
Ulang level, Kembali ke Title, Keluar game) dan daftar kontrol serta tombol demo. Navigasi lewat EventSystem dan
`InputSystemUIInputModule` (Atas/Bawah atau W/S atau D-pad melingkar, Enter atau South untuk menjalankan, mouse yang
melintas ikut memilih), angka 1-4 langsung menjalankan tombol. Selama pause timeScale 0; animasi memakai waktu tak
berskala. Input pemain dikembalikan setelah frame menu ditutup, jadi Enter/Space penutup menu tidak ikut menjadi lompat.
EventSystem dibuat otomatis bila scene belum punya.

**Layar Level Selesai** (`LevelCompleteMenu` + `LevelCompleteView`): saat goal tercapai, input pemain mati dan
jingle menang berbunyi; `showDelay` detik kemudian (bawaan 1,2) panel "Level N Selesai!" muncul berisi waktu, jumlah
mati (dan yang karena jatuh), sisa benang, dan seed, dengan tiga tombol: Lanjut ke level berikutnya, Ulang level (seed
sama), dan Kembali ke Title. Navigasi sama dengan menu pause, angka 1-3 langsung menjalankan tombol. Selama layar
tampil timeScale 0 (musuh dan timer DDA berhenti), menu pause dan tombol demo nonaktif. Memilih tombol memudarkan
jingle, menutup layar dengan kain, lalu merakit level. Layar dibangun dari tema saat Play (tanpa prefab). Tidak ada
layar game over: mati langsung respawn di checkpoint dengan nyawa penuh, sesuai desain dan cara DDA membaca kematian.

**Transisi** (`ScreenFader`, kain gelap dengan gulungan kecil yang berputar): layar dibuka saat masuk level (termasuk
F5/F6/F7 dan level berikutnya), ditutup sebentar saat respawn (mati, F2, R), ditutup setelah memilih tombol di layar Level
Selesai, serta menutup lalu membuka saat pindah scene Title <-> Untai_Main. Murni
presentasi: waktu, input, dan urutan gameplay tidak berubah. Klik ganda selama transisi diabaikan.

**Title Screen**: kolom kiri berisi judul "Untai" dengan benang wol bergelombang dan jarum, subjudul, panel flanel
berisi kolom seed dan tombol Mulai, Mulai dengan Seed, dan Keluar; tombol Mulai langsung terpilih untuk
keyboard/gamepad. Di kanan, diorama `TitleDiorama` berisi Gelendong idle di atas meja kerja dengan bantal jarum,
gulungan, kancing, gunting, dan dinding wallpaper berjendela dari prefab latar Untai_Main, dengan lighting hangat yang
sama.

**HUD debug** tetap OnGUI dan isinya tidak berubah (panel [1] sampai [5] dan banner alur Performance -> DDA ->
Parameter -> Gameplay), kini dengan panel flanel gelap berjahit dan chip alur yang menyala oranye. **F1** (sudah
dipakai `DemoHotkeys`, tidak bentrok dengan InputReader) menyembunyikan atau menampilkannya bersama legenda tombol demo
dan garis debug AI untuk demo visual; defaultnya tampil. Panel ikut memudar saat transisi layar.

**Pemasangan dan penyetelan:** hentikan Play, ubah nilai di `Assets/Data/Resources/Untai/UiTheme.asset` bila perlu,
lalu jalankan **Untai > Setup UI**. Aman diulang: sprite ditulis ulang deterministik, warna/ukuran tema yang sudah
diedit tidak ditimpa, slot sprite hanya diisi bila kosong, prefab UI dibangun ulang dari tema, objek Title Screen
dipakai ulang berdasarkan nama (onClick tombol dan seed input tidak diputus), dan diorama dibangun ulang. `Untai_Main`
tidak diubah.

### Font

UI memakai satu font teks dan satu font judul dari `UiTheme`. Repo belum berisi font bertema, jadi sementara dipakai
**LiberationSans SDF** bawaan TextMesh Pro. Untuk memakai font bertema:

1. Pilih font rounded atau tulisan tangan berlisensi **SIL Open Font License (OFL)**, lalu taruh file `.ttf`/`.otf`
   di `Assets/Art/Fonts` (sertakan file lisensinya, misal `OFL.txt`). File yang namanya mengandung `Title`, `Display`,
   atau `Heading` dipakai untuk judul; satu file saja berarti dipakai untuk keduanya.
2. Jalankan **Untai > Setup UI Font** (membuat `<nama> SDF.asset` dengan atlas dinamis, LiberationSans sebagai
   fallback, dan memperbarui material judul `M_UiTitleText`), lalu **Untai > Setup UI** agar prefab dan Title Screen
   memakai font baru.

## Kontrol

| Tombol | Fungsi |
|---|---|
| A/D atau panah | Gerak |
| Space | Lompat (tahan = lebih tinggi); saat mengayun = lepas dengan dorongan |
| Tahan Shift / J | Kaitkan benang ke jangkar (bola biru, menyala kuning bila terjangkau) |
| Shift / J dekat peti + tahan S | Kaitkan benang ke peti (menyala kuning), tahan S untuk menariknya; lepas Shift/J untuk melepas |
| W/S | Gulung/ulur tali saat mengayun |
| R | Respawn di checkpoint |
| Esc / Start (gamepad) | Menu pause: lanjutkan, ulang level, kembali ke Title, keluar game, plus daftar semua shortcut (Atas/Bawah, Enter/South, atau 1-4) |

## Tombol Demo

| Tombol | Fungsi |
|---|---|
| F1 | Tampilkan/sembunyikan HUD debug (HUD pemain tetap tampil) |
| F2 | Simulasi mati |
| F3 / F4 | Simulasi performa bagus / buruk |
| F5 | Seed acak baru |
| F6 | Ulang level dengan seed sama |
| F7 | Level berikutnya |
| F8 | Reset DDA |
| F9 | Lompat ke chunk berikutnya |
| F10 | Bandingkan seed ini di difficulty mudah dan sulit (A/D geser, W/S zoom, 1/2 main versi itu, G uji Gunting/Ngengat di pratinjau, F10 tutup) |

## Constraint Penempatan (PCG lapis mikro)

Aturan ada di `PCG/PlacementRules.cs` dan diterapkan `ChunkBuilder` setiap chunk dibangun:

| Constraint | Cara kerja |
|---|---|
| Musuh tidak di titik mendarat ayunan | Untuk setiap jangkar, 3 unit pertama platform di kanannya (dalam 8 unit) menjadi zona mendarat. Rentang patroli dipotong zona ini; bila sisa < 1.5 unit, titik spawn ditolak dan diganti titik berikutnya. |
| Gunting hanya di chunk berjangkar | Musuh platform menjadi Gunting dengan peluang `enemyMix`, hanya bila chunk punya jangkar; Gunting membawa posisi jangkar terdekat (`EnemySpawnInfo.anchor`). |
| Ngengat hanya bila benang cukup | `mothCount` Ngengat dipasang hanya bila sisa benang di akhir chunk dikurangi satu gigitan (4) masih >= 2. |
| Pickup di rute berisiko | Pickup diletakkan di bawah busur ayunan atau di atas celah terlebar; chunk tanpa jangkar dan celah tidak mendapat pickup. |

`enemyMix` dan `mothCount` adalah parameter baru di `GameplayParameters` (default 0, ditulis DDA nanti).
`EnemySpawnInfo.kind` memberi tahu modul AI jenis musuh yang harus dibuat. Penolakan constraint tampil di
label chunk dan di panel F10.

## Kurva Ketegangan (PCG lapis makro)

`PCG/TensionCurve.cs` memberi target ketegangan untuk setiap chunk menurut posisinya di level:
naik di awal (bangun), turun (istirahat), lalu naik sampai puncak tepat sebelum goal.

- Ketegangan chunk berasal dari tingkatnya (mudah 0.15, sedang 0.5, sulit 0.85), +0.1 untuk chunk ayun wajib.
- Bobot pemilihan chunk dikali kecocokan dengan target (Gaussian, minimal 0.15), sehingga bobot tingkat
  dari DDA tetap menjadi batas: chunk berbobot 0 tidak pernah terpilih.
- Fase istirahat mengurangi isi chunk: musuh berkurang satu (minimal 1) dan jebakan separuh.
- `tensionCurve` (default 0.5, ditulis DDA) menggeser seluruh kurva turun (0, santai) atau naik (1, tegang).
- Fase dan target tampil di label chunk; panel F10 menggambar target (garis kuning) dan chunk terpilih (batang).

## Validasi Anggaran Benang

Bila `mothCount` > 0, satu gigitan Ngengat (4 satuan jalur) disisihkan dari benang:

- BFS memvalidasi chunk dengan sisa benang yang sudah dikurangi gigitan, termasuk jangkauan tali ayunan.
- Chunk yang tidak muat dalam benang setelah gigitan ditolak.
- Checkpoint dipasang lebih rapat agar jarak antar checkpoint tetap terjangkau setelah digigit.

Alur sistem, keputusan desain per fase, dan skenario demo: [docs/DEV_LOG.md](docs/DEV_LOG.md).
