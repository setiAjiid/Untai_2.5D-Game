# Prompt Pembuatan Model Aset Untai

Kumpulan prompt untuk mengganti semua visual primitif (kapsul, kubus, bola) dengan model Blender,
memakai alur yang sama seperti model pemain **Gelendong**. Satu prompt untuk satu sesi Claude Code.

## Cara pakai

1. Mulai dari `main` yang sudah berisi model sebelumnya (merge dulu PR aset sebelumnya).
2. Buka Blender dan nyalakan server BlenderMCP. Buka juga Unity dengan proyek ini.
3. Salin satu prompt dari bagian [Prompt per aset](#prompt-per-aset) ke sesi baru.
4. Balas setiap checkpoint (konsep, model, animasi, hasil di Unity) sebelum sesi lanjut.

Urutan yang disarankan: Penjaga, Gunting, Ngengat, Jangkar, Checkpoint, Pickup gulungan, Peti tarik,
Jebakan, Goal, lalu Platform (paling besar karena butuh perubahan kode).

## Alur standar

Setiap prompt merujuk ke bagian ini. Langkah dengan tanda **[ACC]** wajib menunggu persetujuan.

1. **Pelajari dulu.** Baca `README.md`, skrip yang disebut di prompt, prefab terkait, dan bagian
   "Model Pemain (Gelendong)" di README sebagai contoh. Catat ukuran collider, renderer yang
   diganti warnanya oleh kode, transform yang digerakkan oleh kode, dan cara objek dibuat
   (prefab dari `PrefabLibrary` atau dibuat langsung dari kode).
2. **[ACC] Preview konsep.** Gambar 3 arah konsep orisinal sebagai SVG inline (bukan artifact),
   lengkap dengan kotak ukuran collider di belakangnya, lalu tabel perbandingan dan rekomendasi.
   - Tema dunia: ruang jahit (kayu, kain, benang, kancing, jarum, peniti, gunting, flanel).
   - Jangan meniru Unravel atau game lain: tanpa nama, karakter, atau gaya yang mirip.
   - Palet harus menyatu dengan Gelendong (kayu hangat, benang oranye `#E2711A`) dan platform hijau sage.
     Bagian yang berganti warna per state harus berupa bagian netral yang jelas terlihat.
3. **Model di Blender lewat BlenderMCP.** Generator 3D berbasis API tidak dipakai (tidak ada API key),
   jadi model dibuat dengan kode, tetapi tidak boleh terlihat seperti tumpukan primitif:
   - bevel dan smooth shading, proporsi chibi/mainan yang lucu, detail kecil yang memberi karakter;
   - satuan meter, depan menghadap -Y, pivot sesuai kebutuhan gameplay (di prompt);
   - material Principled BSDF warna polos saja (tekstur prosedural tidak terbawa ke Unity);
   - preview memakai view transform AgX dengan look Punchy, lighting tiga titik;
   - cek dengan `look` dari beberapa sudut dan perbaiki sampai rapi;
   - simpan `Art/Blender/<Aset>.blend` dan render `Art/Blender/preview/<aset>_preview.png`,
     lalu kirim render ke pengguna.
4. **[ACC] Model.** Tunggu persetujuan atau revisi.
5. **Rig dan animasi (hanya bila prompt memintanya).** Gabungkan potongan jadi satu mesh berbobot kaku
   per tulang, simpan potongan asli di koleksi tersembunyi `<Aset>_Parts_Backup`, buat action terpisah
   per animasi (24 fps, loop bila perlu) dan track NLA per action. Squash/stretch hanya lewat tulang
   daun tanpa anak agar tidak terjadi shear di Unity. Kirim gambar ringkasan pose kunci.
   Bagian yang digerakkan kode (sayap, bilah) dibiarkan sebagai objek terpisah, bukan tulang.
6. **[ACC] Animasi.** Tunggu persetujuan.
7. **Ekspor FBX** ke `Assets/Art/<Kategori>/<Aset>/<Aset>.fbx`: objek terpilih saja, Apply Scalings
   "FBX All", Forward -Z, Up Y, tanpa leaf bones, Bake Animation dengan All Actions (bila ada animasi).
   Verifikasi dengan impor ulang ke scene sementara di Blender, lalu hapus scene itu.
8. **Pasang di Unity.** Unity tidak memakai package Pipeline, jadi buat menu editor
   `Untai > Setup <Aset> Model` di `Assets/Scripts/Editor/<Aset>Setup.cs` (lihat `GelendongSetup.cs`):
   - atur importer (Generic bila ada animasi, nama dan loop klip, `bakeAxisConversion`);
   - buat Animator Controller bila ada animasi, dan komponen runtime yang mengisi parameternya;
   - pasang model sebagai child `Model` di prefab, hapus renderer primitif lama (jangan hanya dimatikan);
   - arahkan field renderer di skrip (misal `bodyRenderer`, `targetRenderer`) ke renderer model yang benar.
     Ingat `renderer.sharedMaterial = ...` hanya mengganti slot material pertama, jadi bagian yang berganti
     warna harus punya renderer sendiri atau slot pertama;
   - collider dan skrip gameplay tidak diubah kecuali prompt menyebutnya;
   - menu harus aman diulang.
   Uji kompilasi dengan `dotnet build` memakai csproj pembungkus sementara di root proyek yang
   meng-import `Assembly-CSharp-Editor.csproj` dan menambahkan file baru, lalu hapus csproj itu.
9. **[ACC] Uji di Unity.** Minta pengguna menjalankan menu dan mencoba di Play mode.
10. **Dokumentasi dan commit.** Tambahkan subbagian aset di README (ukuran, pivot, animasi, menu setup).
    Buat branch `feat/<aset>-model` dari `main`, commit terpisah untuk aset, integrasi, dan README
    dengan gaya pesan repo. Jangan push atau membuat PR tanpa diminta.

## Prompt per aset

### 1. Penjaga (enemy darat)

```text
Buat model untuk musuh Penjaga dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab: Assets/Prefabs/Characters/Enemy.prefab, skrip Assets/Scripts/AI/EnemyBrain.cs (HFSM).
- Visual sekarang: kapsul skala (0.9, 0.8, 0.9), jadi tinggi sekitar 1,6 dan lebar 0,9, dengan collider
  trigger, plus kubus "Visor". Label state ada sekitar 1,4 unit di atas pusat.
- EnemyBrain.bodyRenderer diganti material per state (Patrol hijau, Investigate kuning, Chase oranye,
  Attack merah dan berkedip putih saat ancang-ancang, Flank toska, Retreat ungu, Return biru).
  Bagian model yang berganti warna harus besar dan mudah dibaca, sisanya warna netral.
- Musuh bergerak di bidang X-Y dan menghadap kiri/kanan seperti pemain (serong 30 derajat ke kamera).

Yang diminta:
- Konsep makhluk penjaga bertema ruang jahit yang terasa mengancam tapi tetap lucu.
- Rig dan animasi: Walk (Patrol/Return/Investigate), Run (Chase/Flank), Look (menoleh kiri-kanan saat
  Investigate), AttackWindup (ancang-ancang), AttackLunge (menerjang), Retreat (mundur menghadap pemain).
- Komponen runtime EnemyAnimator yang membaca state EnemyBrain dan kecepatan, lalu memutar model
  menghadap arah gerak. Menu Untai > Setup Penjaga Model memasang semuanya di Enemy.prefab.
```

### 2. Gunting (penjaga jangkar)

```text
Buat model untuk musuh Gunting dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Skrip Assets/Scripts/AI/ScissorsBrain.cs. Gunting TIDAK memakai prefab: ScissorsBrain.Create membuat
  bola "Pivot" (0,18) dan dua kubus BladeA/BladeB (0,95 x 0,09 x 0,09) dari kode, 1,1 unit di atas jangkar.
- Kode membuka dan menutup bilah dengan memutar _bladeA dan _bladeB di sumbu Z lokal (Quaternion.Euler(0,0,±open)).
  Warna state (Patrol, Ambush, Stalk, Strike berkedip putih-merah, Recover, Stunned) dipasang ke renderer bilah.
- Saat Stunned gunting jatuh berputar; saat Strike terbang ke tengah tali.

Yang diminta:
- Konsep gunting jahit yang hidup (punya mata atau ekspresi) tanpa meniru karakter mana pun.
- Model dua bilah terpisah dengan pivot tepat di sekrup, bentuk sudah dalam posisi tertutup, sumbu putar Z.
  Tidak perlu armature: bukaan bilah tetap dikendalikan kode.
- Tambahkan slot prefab "scissors" di PrefabLibrary dan ubah ScissorsBrain.Create agar memakai prefab bila ada
  (fallback primitif tetap jalan), dengan referensi bilah dan renderer diambil dari prefab.
  Bagian bilah yang berganti warna harus renderer sendiri.
- Menu Untai > Setup Gunting Model membuat prefab dan mengisi slot PrefabLibrary.
```

### 3. Ngengat (pemakan benang)

```text
Buat model untuk musuh Ngengat dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Skrip Assets/Scripts/AI/MothBrain.cs (Utility AI). Ngengat TIDAK memakai prefab: MothBrain.Create membuat
  bola "Body" (0,5 x 0,38 x 0,38) dan dua kubus WingL/WingR (0,55 x 0,04 x 0,45) dari kode, plus label.
- Kode mengepakkan sayap dengan memutar _wingL dan _wingR di sumbu Z lokal. Warna aksi (Wander, Makan benang,
  Kabur, Pulang, Kalah) dipasang ke renderer badan (_body).
- Saat dikalahkan ngengat jatuh dan menghilang sampai level dibangun ulang.

Yang diminta:
- Konsep ngengat kecil yang lucu dan sedikit nakal, terbaca jelas dari samping.
- Badan dan dua sayap sebagai objek terpisah; pivot sayap di pangkal sayap, sumbu kepak Z.
  Tidak perlu armature: kepakan tetap dari kode. Bagian yang berganti warna harus renderer badan sendiri.
- Tambahkan slot prefab "moth" di PrefabLibrary dan ubah MothBrain.Create agar memakai prefab bila ada
  (fallback primitif tetap jalan). Menu Untai > Setup Ngengat Model membuat prefab dan mengisi slotnya.
```

### 4. Jangkar (titik kait ayunan)

```text
Buat model untuk Jangkar (anchor ayunan) dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab Assets/Prefabs/Thread/Anchor.prefab, skrip Assets/Scripts/Thread/Anchor.cs.
- Visual sekarang: bola 0,6. targetRenderer diganti antara idleMaterial (biru muda) dan highlightMaterial
  (kuning) saat jangkar terjangkau. Benang pemain terkait ke pusat transform jangkar.
- Gunting bisa berpatroli 1,1 unit di atasnya.

Yang diminta:
- Konsep benda ruang jahit yang jelas terbaca "bisa dikaitkan" (misal kait, peniti, kancing besar), sekitar
  0,6 sampai 0,8 unit, titik kait tepat di pivot.
- Statis, tanpa armature. Bagian yang menyala saat terjangkau harus renderer targetRenderer.
- Menu Untai > Setup Jangkar Model memasang model di Anchor.prefab.
```

### 5. Checkpoint

```text
Buat model untuk Checkpoint dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab Assets/Prefabs/Level/Checkpoint.prefab, skrip Assets/Scripts/Level/Checkpoint.cs.
- Visual sekarang: tiang silinder setinggi 1,5 dan gulungan (spool) di ketinggian 1,6. Renderer "spool"
  berganti idleMaterial (abu) dan activeMaterial (hijau) saat aktif. Trigger 1,2 x 2,5 x 3 dengan center y 1.
- Benang pemain tertambat di checkpoint aktif (lihat ThreadController.TetherPoint dan simpul ThreadKnot di
  ThreadRenderer). Pastikan titik tambat terlihat logis di model.

Yang diminta:
- Konsep tiang/gulungan besar bertema jahit yang terasa sebagai "titik aman", pivot di tanah.
- Animasi sederhana boleh lewat kode (gulungan berputar saat aktif) bila dibutuhkan; armature tidak wajib.
  Bagian yang berganti warna harus renderer "spool".
- Menu Untai > Setup Checkpoint Model memasang model di Checkpoint.prefab.
```

### 6. Pickup gulungan benang

```text
Buat model untuk pickup gulungan benang dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab Assets/Prefabs/Thread/ThreadPickup.prefab, skrip Assets/Scripts/Thread/ThreadPickup.cs.
- Visual sekarang: bola merah muda 0,45 dengan cincin putih, collider trigger. Kode memutar objek di sumbu Y
  dunia dan membuatnya naik-turun, jadi model harus enak dilihat dari semua sisi.
- Pickup menambah panjang benang maksimum; sering diletakkan di dekat busur ayunan.

Yang diminta:
- Konsep gulungan/bola benang kecil yang menarik perhatian, tetap merah muda agar konsisten dengan README,
  ukuran sekitar 0,5, pivot di tengah. Statis, tanpa armature.
- Menu Untai > Setup Pickup Model memasang model di ThreadPickup.prefab tanpa mengubah collider trigger.
```

### 7. Peti tarik

```text
Buat model untuk Peti tarik dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab Assets/Prefabs/Level/PullCrate.prefab, skrip Assets/Scripts/Level/PullCrate.cs dan
  Assets/Scripts/Thread/ThreadPull.cs.
- Visual sekarang: kubus 1,2 (PullCrate.DefaultSize) dengan Rigidbody kinematic. targetRenderer berganti
  idleMaterial (cokelat) dan highlightMaterial (kuning) saat bisa dikait. Pemain memanjat peti ini, jadi
  sisi atasnya harus datar tepat di 1,2 dan collider tidak berubah.

Yang diminta:
- Konsep kotak bertema jahit (misal kotak benang, kotak kancing) yang jelas bisa ditarik dan dipanjat,
  pas di kubus 1,2 dengan pivot di tengah. Statis.
- Bagian yang menyala saat bisa dikait harus renderer targetRenderer.
- Menu Untai > Setup Peti Model memasang model di PullCrate.prefab.
```

### 8. Jebakan

```text
Buat model untuk Jebakan dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab Assets/Prefabs/Level/Trap.prefab, skrip Assets/Scripts/Level/Trap.cs.
- Visual sekarang: tiga kubus duri merah, trigger 1,1 x 0,6 x 2 dengan center y 0,3, pivot di tanah.
  Platform berkedalaman 3, jadi jebakan harus terbaca dari kamera samping.

Yang diminta:
- Konsep jebakan bertema jahit (misal deretan jarum atau peniti terbuka) yang langsung terbaca berbahaya,
  pas di kotak trigger. Statis, tanpa armature.
- Menu Untai > Setup Jebakan Model memasang model di Trap.prefab tanpa mengubah trigger.
```

### 9. Goal

```text
Buat model untuk Goal (akhir level) dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").

Konteks kode:
- Prefab Assets/Prefabs/Level/Goal.prefab, skrip Assets/Scripts/Level/Goal.cs.
- Visual sekarang: gerbang emas dari dua tiang setinggi 3 dan palang atas (lebar total 1,9), label "GOAL"
  di y 3,8. Trigger 1,6 x 3 x 3 dengan center y 1,5, pivot di tanah.

Yang diminta:
- Konsep gerbang akhir yang terasa sebagai hadiah (misal bingkai sulaman atau gerbang dari benang dan kancing),
  muat di sekitar 2 x 3,2, pemain setinggi 2 harus bisa lewat. Animasi idle ringan boleh lewat kode.
- Label "GOAL" boleh dipertahankan atau diganti elemen visual pada model.
- Menu Untai > Setup Goal Model memasang model di Goal.prefab tanpa mengubah trigger.
```

### 10. Platform

```text
Buat visual untuk Platform dengan alur standar di docs/ASSET_PROMPTS.md (bagian "Alur standar").
Aset ini butuh keputusan teknik sebelum modeling, jadi mulai dengan usulan pendekatan dan tunggu ACC.

Konteks kode:
- Prefab Assets/Prefabs/Level/Platform.prefab, skrip Assets/Scripts/Level/PlatformVisual.cs dan
  Assets/Scripts/Level/ChunkBuilder.cs.
- ChunkBuilder membuat platform sebagai pilar dari PillarBottom (-5) sampai permukaan atas, dengan lebar
  berbeda-beda dan kedalaman 3 (PrefabLibrary.platformDepth). Ukuran dipasang lewat localScale pada root,
  jadi model yang dipasang begitu saja akan melar.
- PlatformVisual.SetTier mengganti material targetRenderer per tingkat chunk (mudah hijau sage, sedang biru
  keabuan, sulit ungu). Pemain dan musuh berdiri di permukaan atas.

Yang diminta:
- Usulkan 2 sampai 3 pendekatan, misal: material world-space/triplanar (Shader Graph URP) pada kotak yang sama
  ditambah hiasan tepi atas yang disusun per lebar; atau potongan modular (ujung kiri, tengah, ujung kanan,
  badan pilar) yang disusun ChunkBuilder sesuai lebar dan tinggi. Bandingkan kerja, performa, dan hasil.
- Setelah ACC: konsep visual bertema ruang jahit (misal tumpukan gulungan kain, balok kayu, buku pola),
  tetap membedakan tiga tingkat kesulitan lewat warna, lalu model dan integrasinya.
- Collider dan ukuran platform tidak boleh berubah karena validasi PCG (BFS) bergantung padanya.
```

## Tidak perlu model

- **KillZone:** area mati tak terlihat di bawah level.
- **Simpul benang (ThreadKnot) dan garis benang:** dirender kode di `ThreadRenderer`; simpul bisa ikut
  dirapikan saat mengerjakan Checkpoint.
- **Label state musuh:** teks debug.
