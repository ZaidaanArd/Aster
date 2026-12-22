<p align="center">
  <img src="src/DynamicIsland/Assets/icon.png" alt="Logo Aster: pill hitam dengan dua mata kapsul putih dan bintang kecil merah muda" width="112" />
</p>

# Aster

A tiny island for your desktop. Notch interaktif di tengah atas layar Windows dengan **real-time GPU glassmorphism**, animasi spring morphing, kontrol media + lirik sinkron, kamera studio mini, file shelf, dan focus timer.  
Dibuat dari nol dengan **C# / WPF (.NET 8)** dan **Windows.UI.Composition**.

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4)
![WPF](https://img.shields.io/badge/UI-WPF%20%2B%20DComp-0A0A0E)
![License: MIT](https://img.shields.io/badge/License-MIT-32D74B)

## Preview

<p align="center">
  <img src="docs/aster-preview.png" alt="Aster Floating Glassmorphism - Music &amp; Synced Lyrics" width="860" />
</p>

<p align="center">
  <img src="docs/aster-tabs.png" alt="Aster Tabs - Music Vinyl, Camera Studio, File Shelf &amp; Focus Timer" width="860" />
</p>

<p align="center">
  <img src="docs/aster-settings.png" alt="Aster Settings - Frosted Glassmorphism &amp; Appearance" width="720" />
</p>

## Fitur

### Surface, Glassmorphism & Motion
- **Real-Time GPU Glassmorphism** — blur desktop/wallpaper asli di belakang **Island** dan **SettingsWindow** via `Windows.UI.Composition` (`HostBackdropBrush` → Direct2D `Saturation` *vibrancy* → `GaussianBlur`) dengan *hardware-antialiased rounded clip* yang ikut bergerak 1:1 bersama animasi spring tanpa *resize lag*, dan *fallback* otomatis bila GPU tidak mendukung.
- **4 Surface Theme Presets + Glass Blur Intensity** — **Obsidian** (*smoked dark glass*), **Frosted** (glassmorphism penuh yang bening & bertekstur), **Album Wash** (*colored liquid glass* dinamis mengikuti warna album art), dan **Pure OLED** (hitam pekat tanpa blur), lengkap dengan kontrol **Glass blur** (`Off | Subtle | Frosted | Ultra`) dan **Live Preview** di **Settings → Appearance**.
- **Notch & Floating Island** — mode menempel di tepi atas layar (*Attached*) atau melayang 10px dari tepi atas dengan sudut kapsul penuh (*Floating island*), plus mode garis tipis **Minimal notch** (`160×12`). Tidak muncul di taskbar maupun Alt+Tab.
- **Dynamic Spring Morphing & Bouncy Physics** — ukuran panel menyesuaikan konteks secara elastis:
  - Standar (**Music**, **Shelf**, **Focus**): `500 × 252`
  - **Camera**: morphing elastis (*liquid bouncy spring*) ke `560 × 316`
  - **Music + Lyrics**: morphing halus ke `576 × 268`
- **Navbar Dock Oval Konsentris** — 4 tab (**Music | Camera | Shelf | Focus**) di dalam kapsul oval `284×28` dengan pill *active* & *hover* konsentris (`68×22`, radius `11px`), dot indikator untuk Shelf/Focus, serta animasi geser halus.
- **Stay-open saat Settings dibuka** — saat jendela **Settings** terbuka, notch otomatis terkunci dalam keadaan *expanded* agar setiap perubahan tema, blur, warna, atau mode melayang langsung terlihat secara *live*.
- **Auto-hide saat fullscreen** — otomatis tersembunyi saat game/video fullscreen aktif (bisa dimatikan).

### Media, Lyrics & Audio Controls
- **Compact pill dinamis (`300×38`)** — saat musik diputar menampilkan album art, judul dengan *smooth marquee* (bila panjang), dan equalizer beranimasi; saat idle kembali ke jam/mascot. Klik pill atau hover untuk membuka.
- **Music Player & Dynamic Album Accent** — album art dengan piringan **vinyl yang meluncur keluar & berputar** saat playing, *interactive waveform scrubber* (hover preview, tooltip timestamp, & drag-to-scrub), *breathing ambient glow*, dan transisi warna aksen halus dari warna dominan cover album (fallback `#F6A6C8`).
- **Media Session Switcher** — jika ada lebih dari satu player aktif (Spotify, Apple Music, YouTube/Chrome/Edge/Firefox via Windows GSMTC), klik nama sumber di footer untuk berpindah sesi lewat *in-island glass popover*.
- **Synced Lyrics di dalam Music** — tombol *speech bubble* melebarkan panel ke `576×268` dan membuka kartu lirik kaca (`250px`) di kanan dengan header `LYRICS` + badge status (`● SYNCED` / `PLAIN` / `SEARCHING` / `INSTRUMENTAL`), baris aktif *SemiBold* dengan *accent bar* vertikal tipis & highlight kaca yang bisa dikustom warnanya, *distance dimming*, *vertical edge fade*, klik baris untuk *seek* (dengan tooltip timestamp), *manual-scroll cooldown* 5 detik, fallback plain lyrics, dan cache lokal LRCLIB 30 hari.
- **Scroll-to-Volume & Audio Output Switcher** — scroll mouse wheel di atas island untuk menaik-turunkan volume sistem secara instan (tanpa mengganggu scroll di Lyrics, Shelf, atau Picker), plus ikon speaker di header untuk berpindah perangkat output audio (Speakers ↔ Headset/TWS) atau klik kanan/tengah untuk mute.

### Produktivitas & Utilitas
- **Camera Studio Mini** — layout 2-kolom lega di ukuran morph `560×316`: viewfinder kaca hampir 16:9 (`404×214`) dengan floating HUD pill (`LIVE · <nama kamera>` berdenyut, resolusi/status, & thumbnail foto terakhir yang bisa diklik) + panel *grip* kaca vertikal di kanan (`108×214`) berisi pill toggle **Mirror**, tombol **Shutter** taktil `54×54`, serta tombol utilitas **Switch camera** & **Open folder**. Foto *full-resolution* disimpan ke `Pictures\Aster\Camera`. Kamera hanya aktif saat tab Camera terbuka dan island expanded.
- **File Shelf** — layout 2-kolom dengan *dashed glass drop zone* di kiri (bisa **drag-and-drop** dari Explorer atau **klik untuk browse file** lewat file picker, lengkap dengan counter `0 / 8` & tombol `Clear`) dan daftar *file chip* full-width yang bisa di-scroll di kanan (thumbnail gambar asli atau badge ekstensi berwarna, nama file penuh, `Ukuran · Folder induk`, tombol hover **Reveal in Explorer** & **Hapus**, klik ganda untuk membuka, serta drag keluar ke Explorer/Discord/email). Maksimal 8 item, *session-only*.
- **Focus Timer (Pomodoro)** — preset 25/5/15 (bisa diubah di Settings), ring timer amber bercahaya dengan titik ujung progres, start/pause/reset, *session counter* harian persisten di `settings.json`, chime, dan saran *short/long break* setiap 4 sesi. Saat timer berjalan, compact pill menampilkan sisa waktu.
- **Water Reminder** — toast droplet di pill sesuai interval, 8 water bars + counter `3/8` di header (klik langsung untuk mencatat gelas), otomatis berhenti saat target harian tercapai, dan ditahan saat island disembunyikan.
- **Status Sistem & Mascot Ekspresif** — tanggal, jam, lens dot kamera di tengah header (klik untuk langsung ke tab Camera), indikator Wi-Fi & baterai, toast volume/brightness (WMI event-driven) & charger. Saat idle, jam memudar menjadi mascot bermata kapsul putih (tanpa pupil, gaya robot imut) yang melirik ke arah kursor dengan sedikit efek kedalaman, berkedip (termasuk kedip ganda), bermata sayu saat baterai ≤15%, tersenyum (`^ ^`) + blush saat charger dicolok / target air / fokus selesai, dan saat lama idle tertidur dengan mata terpejam `‿ ‿` dan huruf *z* kecil yang melayang (animasi singkat tiap beberapa detik agar tetap hemat CPU).

### Live Activities & Notifikasi
- **Split Pill (Live Activity)** — saat dua aktivitas berjalan bersamaan (mis. Focus timer + musik), aktivitas kedua "menetes" keluar dari tepi kanan pill menjadi **bubble kaca bulat** dengan *spring squash & stretch*. Bubble berisi ring progres (sisa Focus warna amber, atau progres lagu warna aksen + mini album art) dan bisa diklik untuk membuka tab aktivitas tersebut. Aktivitas yang lebih aktif (timer berjalan / lagu diputar) otomatis menempati pill utama.
- **Notifikasi Windows di Island** — notifikasi baru (WhatsApp, Discord, browser, dll.) membuat pill *morph* menjadi kartu peek `384×64` berisi avatar/ikon app, nama app, judul, dan isi pesan. Hover untuk menahan, klik untuk membuka app, `×` untuk menutup, klik kanan untuk **mute app**. Notifikasi yang datang bersamaan diantrikan dengan badge `+N`; saat panel terbuka tampil sebagai banner kaca di atas konten.
- **Privacy Indicator** — titik hijau (kamera) / oranye (mikrofon) di ujung pill saat app lain memakai kamera/mic, toast `Zoom · using microphone` saat mulai dipakai, dan lens dot di header ikut menyala dengan tooltip daftar app.
- **Bluetooth Toast** — toast saat headset/earbuds, keyboard, atau mouse Bluetooth tersambung/terputus, lengkap dengan level baterai bila perangkat melaporkannya.
- **Sing-along Pill** — saat lagu diputar dan lirik tersinkron tersedia, baris lirik aktif menggantikan judul di compact pill dengan isian *karaoke* kiri→kanan; pill ikut "bernapas" melebar (hingga `440px`) menyesuaikan panjang tiap baris, dan kembali ke judul saat jeda instrumental. Bisa dimatikan di **Settings → Lyrics → Sing along in the pill** (lirik diambil saat lagu berganti).
- **Hero Album Art & Glass Sheen** — album art "terbang" mulus dari pill ke panel Music saat expand (dan kembali saat collapse), plus kilau kaca lembut yang mengikuti kursor.

### Motion, Shelf & Kontrol Cepat
- **Glass blur yang benar-benar tampil** — window blur kini mengaktifkan `DWMWA_USE_HOSTBACKDROPBRUSH`, syarat Windows 11 agar `HostBackdropBrush` merender desktop ter-blur (sebelumnya hanya isian gelap datar).
- **Pill pas isi** — lebar pill menyesuaikan konten: jam idle kecil (`184px`), timer Focus ramping, judul lagu secukupnya (`240–340px`), dan lirik hingga `440px`.
- **Hover swell** — pill sedikit menggembung saat kursor mendekat (±48px), memberi tanda bisa dibuka sebelum benar-benar expand.
- **Gooey morph** — pergantian isi pill (jam ↔ musik) dan antrean notifikasi memakai blur + scale seperti cairan; efek dilepas setelah selesai sehingga idle tetap ringan.
- **Staggered entrance** — saat panel terbuka, header → art → info → footer → dock muncul berurutan (jeda 40ms).
- **Album-art backdrop** — panel Music berlatar cover album yang di-blur lembut (cover diperkecil ke ~20px lalu di-upscale, tanpa shader blur), dengan shade gelap agar teks tetap kontras.
- **Screenshot ke island** — screenshot baru (Win+Shift+S auto-save / Win+PrtScn) muncul sebagai peek bergambar: klik untuk membuka, drag ke app lain untuk berbagi, dan otomatis masuk Shelf.
- **Clipboard history** — tab **Shelf → Clipboard** berisi 10 salinan teks/gambar terakhir; klik untuk copy ulang. Hanya di memori (hilang saat Aster ditutup) dan melewati konten yang ditandai privat oleh password manager.
- **Quick toggles** — tombol di kiri dock membuka 4 tile: mute mikrofon, mute speaker, mode gelap/terang Windows, dan **Silence Aster** (menahan notifikasi, screenshot peek, dan toast Bluetooth; ikon bulan di header).
- **Toast mic & baterai** — toast saat mikrofon di-mute/unmute dan saat baterai turun ke 20% / 10% (sekali per siklus, lengkap dengan estimasi sisa waktu).

### Sing-along, Timer & Info Harian
- **Big lyrics mode** — tombol baru di panel Music (atau double-click album art) melebarkan island menjadi panggung karaoke `640×288`: baris sebelumnya, baris aktif besar dengan isian karaoke, dan baris berikutnya di atas cover ter-blur.
- **Warna album di seluruh UI** — highlight dock, tile quick toggles, ring & tombol Focus, dan highlight lirik ikut warna cover (kembali ke amber saat tidak ada musik). Bisa dimatikan di **Settings → Appearance**.
- **Mascot ikut musik** — equalizer di pill diganti mata mascot mini yang bergoyang mengikuti musik, berkedip, dan tersenyum `^ ^` saat lagu baru dimulai; di malam hari mascot idle lebih cepat mengantuk.
- **Inbox notifikasi** — ikon lonceng di header (dengan titik merah saat ada yang baru) mengubah island menjadi pusat notifikasi `540×312` berisi 30 notifikasi terakhir sesi ini. Ada filter **All / Messages / Screenshots / Reminders** dan bagian **NEW** / **EARLIER**. Notifikasi dari app yang sama ditumpuk (klik untuk membuka tumpukan), screenshot tampil sebagai deretan thumbnail (klik untuk membuka, drag untuk berbagi), dan timer/sholat jadi baris ringkas. Hover kartu untuk salin teks, mute app, atau hapus.
- **Timer bernama** — tombol **Timers** di tab Focus: preset seperti *Masak mie 3m*, *Laundry 40m* (atur di **Settings → Focus → Timers**), beberapa timer sekaligus dengan pause/cancel. Timer berjalan tampil di pill/bubble dengan ring hitung mundur, lalu peek + chime saat selesai.
- **Jadwal sholat** — waktu sholat berikutnya di header, countdown di pill 30 menit sebelumnya, dan pengingat saat waktunya tiba. Dihitung **lokal** dengan metode Kemenag RI (Subuh 20°, Isya 18°, Ashar Syafi'i, ihtiyat 2 menit).
- **Cuaca** — suhu di samping jam idle dan ikon cuaca di header, plus toast bila hujan kemungkinan turun dalam 1 jam (Open-Meteo, tanpa API key, refresh 30 menit).
- **Kecepatan internet live** — saat panel terbuka dan trafik di atas ~300 KB/s, header menampilkan `↓ 4.2 MB/s ↑ 120 KB/s`.
- **Gestur di pill** — swipe horizontal touchpad / tilt wheel di pill: next/previous lagu, atau ±1 menit untuk Focus/timer.

### Musik yang Lebih Hidup & Kontrol Audio
- **Accent pintar** — cover hitam-putih/pudar kini mendapat aksen perak yang serasi (bukan pink cadangan), dan ikon play otomatis gelap/terang mengikuti kecerahan aksen.
- **Visualizer audio asli** — equalizer pill, mascot yang menari, dan waveform di panel bereaksi pada audio sungguhan (WASAPI loopback + FFT 5 band). Audio hanya dianalisis di memori, tidak direkam atau dikirim; capture hanya aktif saat musik diputar dan island terlihat.
- **Album art 3D + swipe** — cover miring mengikuti kursor dengan kilau specular; drag ke kiri/kanan (dengan efek karet) untuk lagu berikutnya/sebelumnya.
- **Volume per aplikasi** — picker **SOUND** (klik ikon speaker) berisi slider volume + mute untuk tiap app yang sedang bersuara (Spotify, browser, Discord, game…), di atas daftar perangkat output.
- **Offset lirik** — tombol `−` / `+` (0,5 detik) di kartu lirik dan Big lyrics untuk lirik yang meleset; tersimpan per lagu.
- **Mode meeting** — saat kamera/mikrofon dipakai app lain, isi notifikasi otomatis disembunyikan, peek screenshot ditahan (tetap masuk Shelf), dan toast Bluetooth/hujan diredam.
- **Share lagu** — tombol share di panel Music: copy "Judul – Artis", link pencarian Spotify, atau link YouTube Music.
- **Settings gaya iOS** — semua halaman dirombak: baris dengan tile ikon berwarna, grup ber-divider, header halaman besar, dan stepper `− 25 +` menggantikan kotak angka.

### Maskot, Welcome Back & Clipboard Pintar
- **Maskot ikut cuaca** — saat idle, maskot menyesuaikan cuaca: tetesan hujan di belakang mata, kilat dan mata melebar saat badai, kacamata hitam di siang yang panas (≥32°C), bintang berkelip di malam cerah, dan kabut yang melayang. Animasinya berupa letupan singkat beberapa detik sekali. Bisa dimatikan di **Settings → Appearance**.
- **Maskot bereaksi** — mata maskot membesar dan melirik ke bawah sesaat sebelum notifikasi muncul. Saat file di-drag ke island, wajah maskot membuka mulut, matanya mengikuti file, lalu "menelan" file yang di-drop (atau menggeleng kalau Shelf penuh).
- **Welcome back** — saat PC dikunci, notifikasi tetap dicatat tapi tidak muncul. Setelah dibuka lagi (minimal 5 menit), maskot menggeliat bangun lalu muncul ringkasan seperti `3 messages · 1 screenshot · Raining now`; klik untuk membuka Inbox. Bisa dimatikan di **Settings → Notifications**.
- **Clipboard pintar** — copy link, kode warna, atau hitungan, dan pill menawarkan aksi selama beberapa detik: **Open github.com**, lingkaran warna `#F6A6C8` dengan opsi salin sebagai `rgb()` (atau sebaliknya), atau `= 101` untuk `12*8+5`. Tanggal, nomor HP, versi, dan IP tidak dianggap hitungan. Semua diproses lokal; bisa dimatikan di **Settings → General**.

### Header, Motion Baru, Alat Produktif & Mode Game
- **Header bisa diatur** — tanggal, sholat berikutnya, lonceng Inbox, air, output audio, kecepatan jaringan, cuaca, Wi-Fi, dan baterai di bagian atas panel bisa disembunyikan satu per satu di **Settings → Appearance → Header**. Jam dan titik kamera selalu tampil.
- **Animasi mengecas** — saat charger dicolok, cincin hijau terisi sampai persen baterai, petir berpendar, lalu label berganti ke perkiraan penuh (`Full in ~1h 10m`) kalau Windows memberikan datanya.
- **Glow warna app** — notifikasi datang dengan cahaya tipis di tepi island berwarna ikon app-nya (hijau WhatsApp, ungu Discord); screenshot, timer, sholat, dan download punya warna sendiri. Bisa dimatikan di **Settings → Appearance**.
- **Maskot iseng** — sebelum tertidur, maskot sesekali celingukan, mengejar lalat kecil, mengintip dari bawah pill, lalu menguap sebelum tidur. Bisa dimatikan di **Settings → Appearance**.
- **Arah ganti lagu** — judul, artis, dan cover lagu baru masuk dari kanan saat Next dan dari kiri saat Previous.
- **Shortcut keyboard** — `Ctrl+Alt+I` buka/tutup island, `Ctrl+Alt+P` Music, `Ctrl+Alt+S` Shelf, `Ctrl+Alt+F` Focus, `Ctrl+Alt+N` Inbox, `Ctrl+Alt+C` color picker. Semua bisa diganti atau dikosongkan di **Settings → General → Shortcuts**; kombinasi yang sudah dipakai app lain ditandai.
- **Color picker** — `Ctrl+Alt+C` atau tile **Pick color** di Quick toggles: layar dibekukan, kaca pembesar 11×11 piksel mengikuti kursor, klik menyalin hex (`#AABBCC`) dan toast menawarkan salin sebagai `rgb()`. `Esc`/klik kanan membatalkan, tombol panah menggeser 1 piksel.
- **Teks dari screenshot** — screenshot dibaca dengan OCR bawaan Windows (di perangkat, tidak dikirim ke mana pun). Peek screenshot mendapat tombol **Copy text**, dan thumbnail di Inbox punya tombol yang sama saat di-hover.
- **Pantau download** — download dari Chrome, Edge, Firefox, dan Opera tampil sebagai live activity (`↓ setup.exe · 34 MB`, atau cincin berputar di bubble). Saat selesai, peek menampilkan ikon file; klik untuk membuka foldernya, drag untuk membagikan file. Saat meeting, nama file disembunyikan.
- **Mode game** — saat game (Steam, Epic, Riot, Roblox, Xbox, GOG, atau fullscreen eksklusif) dimainkan, island menjadi garis tipis, notifikasi disimpan ke Inbox tanpa peek, dan clipboard pintar diam. Setelah selesai (minimal 5 menit) muncul ringkasan seperti `PLAYED 1H 20M · ROBLOX`. Bisa dinyalakan manual dari Quick toggles atau dimatikan di **Settings → Notifications**.

### Settings & Tray
- **Settings Window Glassmorphism** — sidebar beranimasi untuk halaman **General**, **Appearance**, **Lyrics**, **Focus**, **Water**, **Notifications**, dan **About** dengan tata letak kartu, live island preview, live lyric-color preview, water progress, dan real-time backdrop blur yang mengikuti tema aktif.
- **Tray Menu** — *Hide/Show Aster*, *Start with Windows*, *Floating island*, *Minimal notch*, *Show mascot*, *Hide in fullscreen*, *Settings...*, *About Aster*, *Exit*.
- **Ringan saat idle** — timer animasi otomatis berhenti saat idle/tersembunyi (~0,3–1,5% CPU satu core saat tidak ada animasi).

---

## Menjalankan

Versi siap pakai (*self-contained single-file*, tidak perlu install .NET) tersedia di:

```text
dist\Aster.exe
```

Double-click `dist\Aster.exe`, lalu cari ikonnya di system tray (mungkin masuk ke overflow `^` — klik panah itu lalu drag ke taskbar jika ingin selalu terlihat).

> Karena exe belum ditandatangani (*unsigned*), Windows SmartScreen bisa menampilkan peringatan. Klik **More info → Run anyway**.

---

## Pemakaian

| Aksi | Hasil |
|---|---|
| Arahkan kursor ke pill / notch | Panel terbuka dengan animasi spring |
| Klik compact pill | Panel terbuka (now-playing atau jam) |
| Jauhkan kursor | Panel menutup otomatis (delay ~0,3 detik; tetap terbuka bila Settings sedang aktif) |
| Klik tab **Music** | Panel pemutar media (`500×252`) |
| Klik ikon **speech bubble** di Music | Morph ke `576×268` dan buka/tutup kartu lirik sinkron |
| Klik baris lirik | Seek ke timestamp baris tersebut (scroll manual menunda auto-scroll 5 detik) |
| Klik / drag **waveform** | Seek posisi lagu dengan preview & tooltip timestamp |
| Klik nama sumber di footer Music | Buka switcher sesi media (Spotify / browser / player lain) |
| Klik tab **Camera** / lens dot di header | Bouncy morph ke `560×316`; kamera aktif otomatis |
| Klik **Shutter** di tab Camera | Simpan foto *full-resolution* ke `Pictures\Aster\Camera` |
| Toggle **Mirror** | Putar preview kamera kiri-kanan (foto tersimpan tetap orientasi asli) |
| Klik tab **Shelf** | Tampilkan file shelf sementara |
| Drag file ke island / klik area **Drop files** | Tambah file ke shelf (hingga 8 item) |
| Drag chip dari shelf keluar | Copy/attach file ke Explorer, Discord, email, atau app lain |
| Double-click / klik kanan chip Shelf | Buka file dengan app default / *Reveal in Explorer* |
| Klik **Clear** di Shelf | Kosongkan seluruh shelf |
| Klik tab **Focus** | Panel Pomodoro timer dengan ring amber |
| Scroll mouse wheel di island | Naik/turun volume sistem secara instan |
| Klik ikon **speaker** di header | Buka switcher perangkat audio output (klik kanan/tengah = mute) |
| Klik 8 water bars / toast water | Catat satu gelas air |
| Klik ikon **gear** di dock | Buka Settings (notch tetap terbuka selama Settings aktif) |
| Klik / double-click ikon tray | Buka menu cepat / sembunyikan-tampilkan island |

---

## Detail Fitur

### Appearance & Glassmorphism
- **Surface Theme**: pilih **Obsidian** (*smoked dark glass*), **Frosted** (*full glassmorphism*), **Album Wash** (*tinted liquid glass* mengikuti album art), atau **Pure OLED** (hitam pekat tanpa blur).
- **Glass blur**: pilih intensitas blur GPU real-time (**Off**, **Subtle**, **Frosted**, **Ultra**). Saat **Pure OLED** aktif, blur dimatikan total agar 0% overhead GPU.
- **Floating island**: mengapungkan island 10px di bawah tepi atas dengan sudut kapsul penuh yang berinterpolasi mulus saat expand/collapse.
- **Bouncy open/close**: mengaktifkan pantulan spring elastis (termasuk *liquid bounce* saat morphing tab Camera).
- **Tipografi**: UI memakai **Inter** (Regular, Medium, SemiBold) dengan *tabular numerals*; ikon memakai **Segoe Fluent Icons**.

### Camera
- Kamera aktif otomatis hanya saat tab **Camera** terbuka dan island dalam keadaan *expanded*; berpindah tab, collapse, hide, atau masuk fullscreen langsung mematikan kamera.
- Preview hampir 16:9 (`404×214`) dengan *Mirror* aktif secara default. Foto disimpan *full-resolution* (orientasi asli/non-mirror) ke `Pictures\Aster\Camera\camera-YYYYMMDD-HHmmss.jpg`.
- Mendukung tombol **Switch camera** otomatis jika terdeteksi lebih dari satu kamera, serta tombol **Retry** / **Camera settings** jika akses diblokir atau kamera sedang dipakai app lain.
- Tidak memakai mikrofon, tidak merekam video, dan tidak mengunggah data apa pun.

### File Shelf
- Menyimpan **referensi path** (bukan salinan file), maksimal **8 item**, *session-only* (otomatis kosong saat aplikasi ditutup).
- File dapat ditambahkan lewat **drag-and-drop** ke island maupun **klik area Drop files** untuk memilih file lewat dialog Explorer.
- Mendukung thumbnail asli untuk gambar, badge ekstensi berwarna (termasuk warna khusus file kode/konfig), status **Missing** jika file asli dipindah/dihapus, dan scroll mouse langsung di atas daftar saat item > 3.

### Focus Timer
- Pilih **Focus**, **Short break**, atau **Long break** lewat segmented chip (durasi dapat diatur 1–180 menit di **Settings → Focus**).
- Saat berjalan, compact pill menampilkan sisa waktu berwarna amber; saat selesai muncul toast, chime, reaksi senang mascot, dan rekomendasi break (long break setiap 4 sesi).
- Sesi berjalan bersifat *session-only*, sementara **jumlah sesi selesai hari ini** disimpan per tanggal lokal di `settings.json`.

### Water Reminder
- Aktifkan di **Settings → Water**, lalu atur interval (1–240 menit), jam aktif (0–23, mendukung rentang lintas tengah malam seperti `22 → 08`), dan target harian (1–20 gelas).
- Counter disimpan per tanggal lokal di `settings.json` dan otomatis reset setiap pergantian hari.

### Lyrics
- Diambil dari [LRCLIB](https://lrclib.net) hanya saat panel lirik dibuka (hanya mengirim metadata lagu, tanpa data pribadi) dan di-cache lokal selama 30 hari.
- Warna highlight baris aktif & *accent bar* bisa dikustom di **Settings → Lyrics** (swatch atau hex `#RRGGBB`).
- Cache dapat dihapus kapan saja melalui **Settings → General / Data → Clear lyrics cache**.

Pengaturan disimpan di:

```text
%LOCALAPPDATA%\DynamicIsland\settings.json
```

> Path folder tetap menggunakan `DynamicIsland` demi kompatibilitas pengaturan dari versi sebelumnya; nama produk dan executable adalah **Aster**.

---

## Build dari Source

Prasyarat: Windows 10 (1809+) / Windows 11, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
# Build Debug
.\build.ps1

# Build Release
.\build.ps1 -Release

# Jalankan unit test (xUnit: jadwal sholat, parser lirik & notifikasi, accent, timer)
.\build.ps1 -Test

# Publish single-file self-contained exe ke dist\Aster.exe (terkompresi, ~71 MB)
.\build.ps1 -Publish

# Buat installer dist\Aster-Setup-<versi>.exe (butuh Inno Setup 6: winget install JRSoftware.InnoSetup)
.\build.ps1 -Installer
```

Installer memasang Aster per-user tanpa admin ke `%LOCALAPPDATA%\Programs\Aster`, membuat shortcut Start Menu, opsi "Start with Windows", dan uninstall bersih (pengaturan di `%LOCALAPPDATA%\DynamicIsland` tidak dihapus). Exe di dalam installer sengaja tidak dikompresi: unduhan ~49 MB (LZMA), dan app yang terpasang start lebih cepat serta memakai RAM ~45% lebih sedikit dibanding exe portable terkompresi.

Atau langsung dengan `dotnet`:

```powershell
dotnet build src\DynamicIsland\DynamicIsland.csproj -c Debug
dotnet publish src\DynamicIsland\DynamicIsland.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist
```

Jika SDK dipasang per-user (tanpa admin) di `%LOCALAPPDATA%\Microsoft\dotnet`, `build.ps1` otomatis mendeteksi dan mengatur `DOTNET_ROOT`.

## Website

Landing page ada di folder `website/`: Vite + React + TypeScript + Tailwind v4 dengan komponen [shadcn/ui](https://ui.shadcn.com) (Base UI, preset `b2FuHi30iG`). Isinya demo island interaktif yang memakai ukuran dan spring asli app, plus screenshot asli keempat tab. Butuh Node.js 20.19+ atau 22.12+.

```powershell
cd website
npm install
npm run dev
```

Lalu buka alamat yang dicetak Vite (default `http://localhost:5173`). `npm run build` menghasilkan situs statis di `website/dist`, dan `npm run lint` menjalankan ESLint.

Cover album di demo adalah potongan foto Bob Wick, Bureau of Land Management (public domain, Wikimedia Commons).

## Logo & Ikon

Logo Aster adalah pill hitam (island-nya) dengan dua mata kapsul putih dan bintang kecil merah muda `#F6A6C8`. Versi vektornya ada di [`docs/brand/aster-mark.svg`](docs/brand/aster-mark.svg).

Semua ikon app dan website dibuat oleh satu skrip, jadi bentuk dan warnanya selalu sama. Butuh Python 3 dan [Pillow](https://pypi.org/project/pillow/) (`pip install pillow`).

```powershell
python -I tools\make-icons.py
```

Skrip ini menulis ulang:

- `src/DynamicIsland/Assets/icon.ico` (16–256 px) dan `icon.png` untuk app dan tray
- `website/public/icon.png`, `favicon-32.png`, dan `apple-touch-icon.png`
- `docs/brand/aster-mark.svg`

Di ukuran 16–32 px bintangnya dihilangkan dan mata dibulatkan ke piksel penuh supaya tetap tajam di tray. Ikon transparan diberi tepi terang tipis supaya pill hitamnya tidak hilang di taskbar gelap. Tambahkan `--sheet preview.png` untuk melihat semua ukuran di atas latar terang dan gelap.

Logo di website digambar ulang dengan angka yang sama di `website/src/components/aster-mark.tsx`. Kalau bentuknya diubah, ubah juga file itu.

---

## Struktur Proyek

Folder source, namespace, dan nama `.csproj` internal tetap `DynamicIsland` untuk kompatibilitas; nama produk, assembly, dan executable adalah **Aster**.

```text
DynamicIsland.sln
build.ps1                        build, unit test, publish, dan installer (lihat Build dari Source)
src/DynamicIsland/               app WPF (rincian di bawah)
tests/DynamicIsland.Tests/       unit test xUnit: jadwal sholat, parser lirik & notifikasi, accent, timer
installer/Aster.iss              skrip Inno Setup untuk installer per-user
tools/make-icons.py              menggambar logo dan menulis semua ikon app & website
docs/*.png                       screenshot untuk README
docs/brand/aster-mark.svg        logo versi vektor
website/                         landing page (rincian di bawah)
DESIGN.md                        spesifikasi desain glassmorphism awal
App.tsx, index.css               prototipe React dari spesifikasi itu
```

```text
src/DynamicIsland/
├─ App.xaml(.cs)                 startup, single-instance mutex, service wiring
├─ MainWindow.xaml(.cs)          window topmost/transparent, hit-test, DPI sync, backdrop blur host
├─ SettingsWindow.xaml(.cs)      settings window glassmorphism (General, Appearance, Lyrics, Focus, Water, About)
├─ Controls/
│  ├─ IslandView.xaml(.cs)       notch, spring morphing, compact pill, mascot, header, dock, media & toast UI
│  ├─ IslandView.Activities.cs   live activities: split pill bubble, notifikasi, privacy dot, Bluetooth, hero art, sheen
│  ├─ WaveformScrubber.cs        interactive stylized waveform scrubber + hover preview & drag-to-scrub
│  ├─ MarqueeText.cs             smooth horizontal marquee untuk judul lagu panjang
│  ├─ CameraView.xaml(.cs)       tab kamera studio 2-kolom (viewfinder 16:9, floating HUD, grip & shutter)
│  ├─ ShelfView.xaml(.cs)        file shelf 2-kolom (drop/browse zone, glass file chips, drag-out)
│  ├─ FocusView.xaml(.cs)        Pomodoro timer (glowing amber ring, session badge, segmented chips)
│  └─ LyricsView.xaml(.cs)       kartu lirik sinkron (status badge, accent bar, hover seek, vertical fade)
├─ Services/
│  ├─ BackdropBlurHost.cs        GPU desktop backdrop blur + vibrancy + hardware-antialiased rounded clip (+ bubble split pill)
│  ├─ NotificationService.cs     notifikasi Windows (read-only wpndatabase.db) → peek di island
│  ├─ PrivacyService.cs          deteksi app yang memakai kamera/mikrofon (ConsentStore registry)
│  ├─ BluetoothService.cs        connect/disconnect perangkat Bluetooth + baterai
│  ├─ AppIdentity.cs             nama & ikon app dari AUMID / path exe
│  ├─ MediaService.cs            WinRT GSMTC: now playing, artwork, playback controls, multi-session switcher
│  ├─ ArtworkAccent.cs           ekstraksi warna dominan album art
│  ├─ LyricsService.cs           LRCLIB: fetch, LRC parser, cache lokal 30 hari
│  ├─ FocusService.cs            Pomodoro: phase, countdown, persistent daily counter, break suggestion
│  ├─ CameraService.cs           WinRT MediaCapture: preview frames, mirror, full-res photo capture
│  ├─ WaterService.cs            water reminder: interval, active hours, daily goal
│  ├─ AudioService.cs            NAudio: volume, scroll adjust, IMMNotificationClient, output switcher
│  ├─ BrightnessService.cs       WMI brightness event-driven (dengan fallback polling)
│  ├─ BatteryService.cs          status baterai & charging
│  ├─ NetworkService.cs          status konektivitas Wi-Fi
│  ├─ FullscreenWatcher.cs       deteksi aplikasi/game fullscreen
│  ├─ SettingsService.cs         persistensi settings JSON
│  ├─ ColorHex.cs                parser & formatter warna hex
│  ├─ StartupService.cs          autostart Windows registry
│  ├─ TrayService.cs             system tray NotifyIcon + context menu
│  └─ DebugLog.cs                diagnostic log (khusus build Debug)
├─ Interop/
│  ├─ DCompGlassInterop.cs       Windows.UI.Composition & ComWrappers IGraphicsEffectD2D1Interop (tanpa NuGet)
│  ├─ PolicyConfigInterop.cs     COM IPolicyConfig untuk ganti default audio playback device
│  ├─ ShellItemInterop.cs        IShellItem / IShellItemImageFactory untuk nama & ikon app
│  └─ NativeMethods.cs           P/Invoke Win32 (window styles, DWM, DPI, cursor, monitor)
├─ Assets/                       ikon app, glass-noise.png, font Inter (Regular/Medium/SemiBold + OFL.txt)
└─ Themes/Theme.xaml             glass brushes, tipografi, style tombol/toggle/tab/scrollbar
```

```text
website/
├─ index.html                    judul, meta tag, og:image
├─ public/                       ikon, og-image, screenshot tab (tabs/), cover album demo (art/)
└─ src/
   ├─ App.tsx                    susunan halaman; dock island di hero membuka tab yang sama di Tour
   ├─ index.css                  token warna terang/gelap, animasi masuk, transisi ganti tema
   ├─ lib/site.ts                versi, ukuran installer, link download & repo
   ├─ sections/                  header, hero, features, tour, privacy, faq, cta, footer
   └─ components/
      ├─ island/                 demo island: ukuran asli dari IslandView, state demo, glyph
      ├─ theme-toggle.tsx        ganti tema dengan lingkaran yang tumbuh dari tombol
      ├─ aster-mark.tsx          logo (angka yang sama dengan tools/make-icons.py)
      ├─ reveal.tsx              animasi muncul saat di-scroll
      └─ ui/                     komponen shadcn/ui
```

---

### Notifications
- Aster adalah app Win32 *unpackaged*, sehingga API `UserNotificationListener` (butuh package identity) tidak tersedia. Sebagai gantinya Aster membaca riwayat notifikasi Windows milik user secara **read-only** dari `%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db`. Tidak ada data yang dikirim ke mana pun.
- Atur di **Settings → Notifications**: aktif/nonaktif, sembunyikan isi pesan (*message preview*), izinkan saat Focus berjalan, serta daftar app yang bisa di-*mute*/*unmute*.
- Privacy indicator membaca `CapabilityAccessManager\ConsentStore` di registry (sumber yang sama dengan ikon privasi taskbar Windows); kamera Aster sendiri tidak dihitung.

### Lokasi, Sholat & Cuaca
- Isi kota di **Settings → General → Location** lalu tekan **Find**: hanya nama kota yang dikirim ke Open-Meteo Geocoding, sekali. Koordinat disimpan di `settings.json`.
- Jadwal sholat dihitung di PC ini tanpa jaringan. Cuaca mengirim koordinat ke Open-Meteo tiap 30 menit (bisa dimatikan).

## Keterbatasan

- **Memori**: sekitar 200–220 MB untuk versi installer, dan ~370 MB untuk exe portable terkompresi (assembly didekompresi ke memori saat start).
- **GPU Glassmorphism**: memerlukan dukungan `Windows.UI.Composition` `HostBackdropBrush` (Windows 10 1809+ / Windows 11 dengan GPU aktif). Pada sesi RDP/VM tertentu yang tidak mendukung, Aster otomatis *fallback* ke mode kaca transparan biasa.
- **Brightness**: hanya untuk layar internal laptop. Monitor eksternal membutuhkan DDC/CI (belum diimplementasikan).
- **Metadata media**: bergantung pada aplikasi pemutar (Spotify, YouTube, Apple Music berjalan baik; app DRM tertentu mungkin tidak mengekspos metadata).
- **Waveform**: bersifat *stylized* deterministik dari metadata lagu (Windows media session tidak menyediakan sampel audio mentah).
- **Album accent**: diambil dari warna dominan artwork; cover grayscale atau sangat gelap memakai fallback `#F6A6C8`.
- **Lyrics**: bergantung pada ketersediaan di LRCLIB.
- **Fullscreen exclusive**: tidak dapat ditimpa oleh window topmost standar; island otomatis disembunyikan.
- **Camera**: memerlukan izin kamera Windows; preview di-throttle ~15fps (`640×360`) agar ringan, sedangkan foto tetap *full-resolution*. Jika OneDrive mengalihkan folder Pictures, hasil foto ikut tersimpan ke folder tersebut.
- **Notifikasi**: muncul ~1 detik setelah Windows mencatatnya; notifikasi yang disembunyikan Windows (mis. app yang notifikasinya dimatikan di Windows Settings) tidak tercatat sehingga juga tidak tampil.
- **Teks dari screenshot**: memakai bahasa OCR yang terpasang di Windows untuk akun Anda (fallback English). Huruf yang bahasanya tidak terpasang mungkin tidak terbaca.
- **Pantau download**: ukuran total tidak diketahui dari file sementara browser, jadi yang tampil adalah ukuran yang sudah diterima, bukan persen. Hanya folder Downloads utama yang dipantau.
- **Mode game**: game dikenali dari folder library dan daftar nama exe; game di luar itu yang berjalan di jendela biasa (bukan fullscreen eksklusif) bisa dinyalakan manual lewat Quick toggles.
- **Unsigned binary**: executable belum ditandatangani, sehingga Windows SmartScreen dapat menampilkan peringatan saat pertama kali dijalankan.

---

## Roadmap

Ide pengembangan berikutnya: quick reply notifikasi dan dukungan multi-monitor (saat ini island selalu tampil di monitor utama).

---

## Lisensi

MIT — lihat [LICENSE](LICENSE).

UI memakai font [Inter](https://rsms.me/inter/) oleh The Inter Project Authors dengan lisensi SIL Open Font License 1.1 (teks lisensi ada di `src/DynamicIsland/Assets/Fonts/OFL.txt`).

Website memakai font Inter dan [DM Sans](https://fonts.google.com/specimen/DM+Sans) (The DM Sans Project Authors), keduanya dengan lisensi SIL Open Font License 1.1 dan dimuat dari paket [Fontsource](https://fontsource.org). Cover album di demo website adalah foto public domain dari Wikimedia Commons (lihat bagian Website).
