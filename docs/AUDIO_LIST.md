# Daftar Audio Untai (SFX dan BGM)

Status: proyek belum punya file audio maupun `AudioSource`. Daftar ini disusun dari mekanik dan event yang
sudah ada di kode, supaya tiap suara punya titik pemicu yang jelas.

**Arah suara:** tema kerajinan jahit. Pakai bahan "lembut": kayu, kain, wol, kancing, gunting logam kecil,
kotak musik, dan alat petik. Hindari suara keras dan metalik berlebihan; game ini hangat dan senja.

Prioritas: **P1** wajib untuk demo, **P2** sangat disarankan, **P3** polish.

## BGM (musik latar)

| # | Nama file usulan | Dipakai di | Suasana dan instrumen | Loop | Prio |
|---|---|---|---|---|---|
| B1 | `bgm_title` | Title Screen (Gelendong idle) | Tenang, hangat, kotak musik + gitar akustik/ukulele, tempo lambat | Ya | P1 |
| B2 | `bgm_level_calm` | Gameplay, fase "bangun" dan "istirahat" kurva ketegangan | Ringan dan penasaran, pizzicato senar, glockenspiel, perkusi kayu tipis | Ya | P1 |
| B3 | `bgm_level_tense` | Gameplay, fase "puncak" (chunk sulit sebelum goal) atau saat Penjaga **Chase** | Tempo lebih cepat, layer perkusi dan bass ditambah. Idealnya stem yang sama dengan B2 agar bisa crossfade | Ya | P2 |
| B4 | `bgm_pause` | Menu pause | Versi B2 yang di-low-pass/diredam (bisa lewat AudioMixer, tanpa file baru) | – | P3 |
| B5 | `jingle_level_clear` | `GameEvents.GoalReached` | Fanfare pendek 3 sampai 5 detik, kotak musik + lonceng | Tidak | P1 |
| B6 | `jingle_game_over` | Nyawa habis (`PlayerDied` terakhir) | Melodi turun yang lembut, 2 sampai 4 detik | Tidak | P2 |
| B7 | `amb_workroom` | Latar gameplay (dinding wallpaper, meja kerja) | Ambience ruang: detak jam pelan, angin dari jendela, derit kayu sesekali | Ya | P3 |

Catatan: B2/B3 sebaiknya dibuat sebagai **stem berlapis** (layer dasar + layer ketegangan) supaya DDA dan
kurva ketegangan bisa mengatur intensitas musik dengan menaikkan volume layer, bukan ganti lagu.

## SFX Pemain (Gelendong)

| # | Nama file usulan | Pemicu di kode | Deskripsi | Varian | Prio |
|---|---|---|---|---|---|
| P1 | `sfx_footstep_wood` | Animasi Run (`PlayerAnimator`) | Ketukan kayu kecil di atas kain/papan | 3–4 | P2 |
| P2 | `sfx_jump` | `PlayerMotor.Jumped` | "Whoop" kecil + gesek kain | 2 | P1 |
| P3 | `sfx_land` | `PlayerMotor.Landed` (volume dari kecepatan jatuh) | Bunyi gedebuk empuk kayu di kain | 2 (ringan, berat) | P1 |
| P4 | `sfx_player_hurt` | `GameEvents.PlayerDamaged` | Tusukan jarum + "aduh" kecil (tanpa suara vokal juga boleh) | 2 | P1 |
| P5 | `sfx_life_lost` | `PlayerHud` nyawa kancing retak dan jatuh | Kancing retak lalu jatuh memantul | 1 | P2 |
| P6 | `sfx_death_fall` | `PlayerDied(DeathCause.Fall)` | Whoosh jatuh turun nada | 1 | P1 |
| P7 | `sfx_respawn` | `PlayerHealth.BeforeRespawn` / respawn di checkpoint | Benang tergulung cepat + "pop" lembut | 1 | P1 |

## SFX Benang

| # | Nama file usulan | Pemicu di kode | Deskripsi | Varian | Prio |
|---|---|---|---|---|---|
| T1 | `sfx_thread_unravel_loop` | `ThreadController` saat benang terurai (pemain maju) | Desis gulungan berputar, loop, pitch ikut kecepatan | Loop | P2 |
| T2 | `sfx_thread_rewind_loop` | Benang tergulung saat pemain mundur | Versi T1 yang lebih tinggi/terbalik | Loop | P3 |
| T3 | `sfx_thread_low_warning` | Peringatan benang menipis (bar merah berdenyut) | Detak/ping lembut berulang, makin cepat saat makin habis | 1 | P1 |
| T4 | `sfx_thread_taut` | Benang tegang (habis, tertahan) | Senar tertarik, berderit | 1 | P2 |
| T5 | `sfx_anchor_hook` | `ThreadSwing` mulai mengait jangkar | Lemparan benang + "tak" kancing kayu | 2 | P1 |
| T6 | `sfx_swing_whoosh_loop` | Selama berayun (`IsSwinging`) | Angin, volume dari kecepatan ayun | Loop | P2 |
| T7 | `sfx_swing_release` | `ThreadSwing.Released(withBoost)` | Lepas benang; versi boost lebih bertenaga | 2 (normal, boost) | P1 |
| T8 | `sfx_anchor_in_range` | Muka kancing jangkar menyala saat terjangkau | Kilau/denting kecil | 1 | P3 |
| T9 | `sfx_crate_hook` | `ThreadPull` mengait peti tarik | Kait benang ke kotak kayu | 1 | P2 |
| T10 | `sfx_crate_drag_loop` | Peti diseret (`PullCrate`) | Kotak kayu digeser di atas papan/kain | Loop | P2 |
| T11 | `sfx_thread_pickup` | `GameEvents.ThreadPickedUp` | Bola wol "pluk" + kilau naik | 1 | P1 |

## SFX Musuh

| # | Nama file usulan | Pemicu di kode | Deskripsi | Prio |
|---|---|---|---|---|
| E1 | `sfx_penjaga_step` | `EnemyAnimator` Walk/Run | Langkah bantal empuk | P3 |
| E2 | `sfx_penjaga_alert` | `EnemyBrain` masuk **Investigate** | "Hm?" / bunyi tanya pendek | P2 |
| E3 | `sfx_penjaga_spot` | `EnemyBrain` masuk **Chase** | Sengatan nada pendek (stinger) tanda ketahuan | P1 |
| E4 | `sfx_penjaga_windup` | `EnemyBrain` Attack (AttackWindup) | Jarum ditarik, tegang | P2 |
| E5 | `sfx_penjaga_lunge` | AttackLunge | Tusukan cepat "swish" | P1 |
| E6 | `sfx_penjaga_lose` | Masuk **Return** setelah kehilangan target | Gumaman kecewa | P3 |
| E7 | `sfx_moth_flutter_loop` | `MothBrain` selama hidup (Wander) | Kepak sayap kain, spasial 3D | P2 |
| E8 | `sfx_moth_bite` | `AIEvents.ThreadBitten` / `ThreadBittenAt` | Gigitan + benang tersentak | P1 |
| E9 | `sfx_moth_defeated` | `AIEvents.MothDefeated` | "Puff" pompom + serat terlepas | P1 |
| E10 | `sfx_moth_flee` | `MothAction.Flee` | Kepak cepat menjauh | P3 |
| E11 | `sfx_scissors_open_close` | `ScissorsVisual` bilah membuka-tutup (Patrol/Stalk) | "Snip-snip" pelan logam kecil | P2 |
| E12 | `sfx_scissors_strike` | `ScissorsState.Strike` | Bilah mengayun cepat | P1 |
| E13 | `sfx_thread_cut` | `AIEvents.ThreadCut` / `ThreadCutAt` | **Snip** tajam + benang putus jatuh | P1 |
| E14 | `sfx_scissors_stunned` | `ScissorsState.Stunned` (ditendang pemain) | "Klang" logam + bintang berputar | P2 |

## SFX Level dan Objek

| # | Nama file usulan | Pemicu di kode | Deskripsi | Prio |
|---|---|---|---|---|
| L1 | `sfx_checkpoint` | `GameEvents.CheckpointReached` | Gulungan berputar + denting hangat (menyambut konfeti) | P1 |
| L2 | `sfx_trap_hit` | `Trap` mengenai pemain | Tusukan jarum (bisa pakai P4 + layer jarum) | P2 |
| L3 | `sfx_goal_reach` | `GameEvents.GoalReached` (sebelum jingle B5) | Medali kancing emas berdenting | P1 |
| L4 | `sfx_goal_idle_loop` | Medali goal berputar | Kilau pelan, spasial, terdengar saat dekat | P3 |
| L5 | `sfx_passing_needle` | Jarum/pita lewat di depan kamera (`BackdropBuilder` lapis Near) | Whoosh lewat, panning kiri ke kanan | P3 |

## SFX UI dan Sistem

| # | Nama file usulan | Pemicu di kode | Deskripsi | Prio |
|---|---|---|---|---|
| U1 | `sfx_ui_hover` | `UiButtonFx` pilih/hover tombol | Tik kancing kecil | P1 |
| U2 | `sfx_ui_click` | Tombol ditekan (Mulai, Lanjut, dsb.) | Klik kancing kayu | P1 |
| U3 | `sfx_ui_back` | Kembali/Batal | Klik lebih rendah | P2 |
| U4 | `sfx_pause_open` / `sfx_pause_close` | `PauseMenuView` buka/tutup | Kain dibentangkan / dilipat | P2 |
| U5 | `sfx_screen_transition` | `ScreenFader` | Whoosh kain lembut | P3 |
| U6 | `sfx_seed_type` | Mengetik di kolom seed Title | Ketukan mesin tik kecil | P3 |
| U7 | `sfx_dda_shift` | `DDAManager` ganti state (Struggling / Balanced / TooEasy), hanya untuk demo/HUD debug | Bunyi notifikasi netral | P3 |

## Ringkasan jumlah

| Kategori | P1 | P2 | P3 | Total |
|---|---|---|---|---|
| BGM / jingle / ambience | 3 | 2 | 2 | 7 |
| Pemain | 5 | 2 | 0 | 7 |
| Benang | 4 | 5 | 2 | 11 |
| Musuh | 6 | 5 | 3 | 14 |
| Level | 2 | 1 | 2 | 5 |
| UI | 2 | 2 | 3 | 7 |
| **Total** | **22** | **17** | **12** | **51** |

## Saran teknis

- **AudioMixer** dengan grup `Master > Music / SFX / UI / Ambience`, supaya volume bisa diatur di menu pause dan
  musik bisa di-low-pass saat pause (menggantikan file B4).
- Buat satu `AudioDirector` yang berlangganan ke `GameEvents` dan `AIEvents` (meniru pola `VfxDirector`), jadi
  modul gameplay tidak perlu tahu soal audio.
- SFX yang sering muncul (langkah, lompat, mendarat, gigitan) diberi **variasi pitch acak ±5–10%** dan beberapa
  varian file agar tidak monoton.
- Suara musuh (Penjaga, Ngengat, Gunting) dan objek level dibuat **spasial** agar pemain bisa mendengar bahaya
  sebelum terlihat; UI dan musik 2D.
- Format: BGM `.ogg` (Streaming / Compressed In Memory), SFX pendek `.wav` (Decompress On Load).
- Sumber aset bebas lisensi yang cocok: Freesound (CC0), Kenney Audio, OpenGameArt, Pixabay Music.
  Catat lisensi tiap file di `docs/` untuk laporan EAS.
