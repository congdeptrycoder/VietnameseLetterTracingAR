# Bé Ngoan Học Viết (`VietnameseLetterTracing`)

Ứng dụng thực tế tăng cường (**AR**) hỗ trợ dạy và luyện viết chữ cái
- **Đối tượng**: Học sinh <= 6 tuổi
- **Bộ 5 chữ cái AR hỗ trợ đầy đủ (`ă`, `â`, `b`, `c`, `ơ`):** Có đủ mô hình 3D theo nét (`LetterAw.fbx`, `LetterAa.fbx`, `LetterB.fbx`, `LetterC.fbx`, `LetterOw.fbx`), thẻ nhận diện Vuforia (`letter_marker`), ảnh nét mẫu tập vẽ có đánh số thứ tự (`trace_guide_aw`, `trace_guide_aa`, `trace_guide_b`, `trace_guide_c`, `trace_guide_ow`), ảnh đối chiếu chấm điểm (`word_aw`, `word_aa`, `word_b`, `word_c`, `word_ow`) và luật kiểm tra thứ tự/hướng kéo nét riêng cho từng chữ.
- **Quét marker chữ AR (Vuforia Engine 11.4.4):** Hiển thị mô hình chữ 3D nổi khối chạy theo từng nét viết (`StrokeReveal`) kết hợp đổ bóng mềm xuống mặt thẻ (`StrokeShadow`).
- **Tương tác nút AR 3D ngoài đời thực:** Bấm nút AR 3D đặt cạnh thẻ giấy hoặc đặt trên mặt bàn bằng thao tác chạm màn hình hoặc **chụm ngón trỏ + ngón cái (`Pinch-to-Click`)** trước camera; có chế độ **Ẩn nút 2D** để tương tác hoàn toàn trong không gian AR.
- **Luyện viết trên máy (Màn hình cảm ứng):** Vở 4 ô ly tiểu học chuẩn, có lớp nét chữ mẫu mờ đánh số thứ tự & chiều kéo nét cho từng chữ cái (bật/tắt được), nút xóa viết lại nhanh.
- **Luyện viết trên giấy vở ô ly thật:** Sử dụng **Vuforia Ground Plane (ARCore)** đặt 3 nút AR lên mặt bàn, chụp ảnh từ camera AR, tự động **nắn phối cảnh toán học Homography 3×3 về góc nhìn thẳng 90°**, tách trang giấy trắng, khử dòng kẻ ô ly xanh và trích xuất nét bút.
- **Chấm điểm tự động & Khen thưởng Lớp 1:** Chuẩn hóa bộ xương nét chữ (**Zhang-Suen Skeletonization**) + chấm độ khớp **Dilated IoU** + kiểm tra **thứ tự và hướng kéo nét** (đầy đủ cho cả `a`, `ă`, `â`, `b`, `c`, `ơ`), trả về màn hình Cúp vàng, 1–3 Ngôi sao động, ảnh đối chiếu nét viết và lời nhắc thân thiện (font **Montserrat** chữ to, nút bo tròn kèm biểu tượng trực quan).

---

## 1. Khả năng tương thích nền tảng (Dự án có chỉ chạy trên Android không?)

Dự án được thiết kế với **Android là nền tảng xuất bản chính**, tuy nhiên khả năng chạy cụ thể trên từng môi trường như sau:

| Môi trường / Thiết bị | Trạng thái hỗ trợ | Ghi chú chi tiết |
| :--- | :--- | :--- |
| **Điện thoại / Máy tính bảng Android** | **Hỗ trợ đầy đủ 100% (Khuyên dùng)** | Xuất file `.apk` cài đặt và chạy độc lập mọi tính năng: Quét thẻ AR, Đổ bóng 3D, MediaPipe Hand Tracking, Vuforia Ground Plane (ARCore) trên mặt bàn thật và Chấm điểm. |
| **Unity Editor trên PC (Windows / macOS)** | **Chạy thử trực tiếp được (`Play Mode`)** | Có sẵn thư viện native cho PC (`mediapipe_c.dll` / `.dylib`) và Vuforia Webcam. Dùng Webcam laptop/USB hoặc **DroidCam** để test ngay trên máy tính. Chế độ *Viết trên giấy* có sẵn cơ chế click chuột giả lập mặt bàn trên Editor. |
| **Xuất file `.exe` cho Windows** | **Không hỗ trợ** | Vuforia Engine không hỗ trợ xuất bản ứng dụng chạy độc lập dưới dạng Windows Standalone (`.exe`). |
| **iOS (iPhone / iPad)** | **Có thư viện, nhưng cần máy Mac + Xcode để build** | Cả Vuforia `11.4.4` và MediaPipe `0.16.3` trong `Packages/` đều có sẵn plugin iOS (`MediaPipeUnity.framework`), nhưng không thể xuất bản từ máy Windows. |

> **Kết luận:** Nếu bạn đang làm việc trên máy tính **Windows**, bạn có thể **chạy thử trực tiếp trong Unity Editor (Play Mode + Webcam)** để kiểm tra nhanh, còn để xuất ra ứng dụng cài lên thiết bị cầm tay chạy độc lập thì **chỉ build và cài cho thiết bị Android**.

---

## 2. Yêu cầu chuẩn bị

### 2.1. Trên máy tính dùng để Build
1. **Unity Hub** và **Unity Editor phiên bản `6000.6.9f1` (Unity 6)** *(hoặc bản Unity 6000.x tương thích)*.
2. Trong **Unity Hub > Installs > Add modules** của bản Unity đang dùng, bắt buộc tích chọn đủ cụm **Android Build Support**:
   - `Android Build Support`
   - `OpenJDK`
   - `Android SDK & NDK Tools`
3. **Đường dẫn thư mục dự án:** Giữ dự án ở đường dẫn không có dấu tiếng Việt và không có ký tự đặc biệt (ví dụ: `D:\BTVN\AR\final_project\VietnameseLetterTracing_Android`) để tránh lỗi trình biên dịch Android NDK/Gradle.
4. **Git** (khuyên dùng [Git for Windows](https://git-scm.com/download/win)) để clone dự án.
5. **Hai gói lõi phải tải riêng:** `com.ptc.vuforia.engine-11.4.4.tgz` (~132 MB) và `com.github.homuler.mediapipe-0.16.3.tgz` (~277 MB) **không có trên GitHub** vì vượt giới hạn 100 MB/file. Xem hướng dẫn tải tại [Mục 3](#3-tải-dự-án-về-máy--bổ-sung-các-gói-bắt-buộc).

### 2.2. Trên điện thoại / máy tính bảng Android
- **Hệ điều hành:** **Android 10.0 trở lên** (`Minimum API Level 29`).
- **Vi xử lý:** Kiến trúc **64-bit (`ARM64` / `arm64-v8a`)**.
- **Camera sau:** Hoạt động tốt, lấy nét tự động (Autofocus).
- **Hỗ trợ nhận diện mặt bàn (ARCore):** Vào **CH Play (Google Play Store)** kiểm tra và cài đặt / cập nhật **Google Play Services for AR** để tính năng quét mặt bàn thật trong chế độ *Viết trên giấy* hoạt động ổn định nhất.

### 2.3. Học cụ chuẩn bị cho buổi học / kiểm thử
1. **5 Thẻ chữ cái AR (Marker):** In màu rõ nét trên giấy A4/A5 phẳng (không cán bóng lóa), hoặc mở ảnh trực tiếp trên một màn hình máy tính/máy tính bảng khác để quét thử (nằm trong thư mục `Assets/DataLetter/markers/`):
   - Thẻ chữ **ă** (`ImageTarget_a2`): `Assets/DataLetter/markers/a2.jpg`
   - Thẻ chữ **â** (`ImageTarget_a3`): `Assets/DataLetter/markers/a3.jpg`
   - Thẻ chữ **b** (`ImageTarget_b`): `Assets/DataLetter/markers/b.jpg`
   - Thẻ chữ **c** (`ImageTarget_c`): `Assets/DataLetter/markers/c.jpg`
   - Thẻ chữ **ơ** (`ImageTarget_o3`): `Assets/DataLetter/markers/o3.jpg`
2. **Vở 4 ô ly tiểu học + bút viết rõ nét** (bút mực tím/xanh đậm/đen hoặc bút chì đậm 2B trở lên) để trải nghiệm chế độ **Viết trên giấy**.

---

## 3. Tải dự án về máy & bổ sung các gói bắt buộc

> [!IMPORTANT]
> Repo GitHub **không chứa** thư mục `Library/` (cache Unity, tự sinh lại khi mở dự án) và **không chứa 2 file `.tgz`** trong `Packages/`. Phải đặt đủ 2 file `.tgz` vào `Packages/` **trước khi mở dự án bằng Unity**, nếu không Unity sẽ báo lỗi thiếu package / vào *Safe Mode*.

### Bước 1: Clone dự án từ GitHub
Mở **PowerShell** / **Git Bash** tại thư mục muốn lưu (đường dẫn **không dấu, không khoảng trắng**, ví dụ `D:\Projects`) và chạy:

```bash
git clone https://github.com/congdeptrycoder/VietnameseLetterTracingAR.git VietnameseLetterTracing_Android
cd VietnameseLetterTracing_Android
```

Nếu đã clone trước đó, cập nhật bản mới nhất bằng:

```bash
git pull origin main
```

> [!TIP]
> **Lưu ý khi `git pull origin main` sang máy khác:**
> - Hai file `.tgz` nằm trong `.gitignore` nên `git pull` **không làm mất** 2 file bạn đã đặt sẵn trong `Packages/`.
> - Thư mục `.utmp/` (cache biên dịch CMake/NDK cục bộ của Unity 6) đã được đưa vào `.gitignore` để tránh lỗi sai đường dẫn NDK giữa các máy tính khác nhau khi build `.apk`.
> - **Bắt buộc giữ kết nối Internet** khi mở lại dự án trong **Unity `6000.6.9f1`** sau khi `clone` hoặc `pull` để Unity Package Manager tự tải/đồng bộ toàn bộ các gói trong `Packages/manifest.json` (URP `17.7.0`, Input System `1.20.1`, uGUI `2.6.0`, Netcode/Multiplayer/Transport...) vào `Library/PackageCache/` và tự import đầy đủ bộ ảnh mẫu mới (`Assets/Resources/UISprites/trace_guide_*.png` & `Assets/Resources/Chamdiem/word_*.png`).

### Bước 2: Tải gói MediaPipe Unity Plugin `0.16.3`
1. Truy cập trang Releases: <https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3>
2. Ở mục **Assets**, tải file **`com.github.homuler.mediapipe-0.16.3.tgz`**.
3. Chép file vào thư mục `Packages/` của dự án, **giữ nguyên tên file**:
   ```
   VietnameseLetterTracing_Android/Packages/com.github.homuler.mediapipe-0.16.3.tgz
   ```

### Bước 3: Tải gói Vuforia Engine `11.4.4`
1. Đăng nhập / đăng ký tài khoản miễn phí tại <https://developer.vuforia.com/downloads>.
2. Ở mục **SDK > Unity**, chọn phiên bản **Vuforia Engine 11.4.4** (nếu trang chỉ hiển thị bản mới nhất, mở mục *Previous versions / Archive*) và tải file **`add-vuforia-package-11-4-4.unitypackage`**.
3. Lấy file `.tgz` từ gói này theo **1 trong 2 cách**:
   - **Cách 1 (đơn giản nhất):** Nhờ người đã có dự án gửi trực tiếp file `com.ptc.vuforia.engine-11.4.4.tgz` (qua Google Drive, USB...) rồi chép vào `Packages/`.
   - **Cách 2 (tự tạo từ bản chính thức):** Mở một dự án Unity trống bất kỳ bằng cùng phiên bản Unity → **Assets > Import Package > Custom Package...** → chọn file `add-vuforia-package-11-4-4.unitypackage` → bấm **Import**, khi hiện hộp thoại Vuforia thì bấm **Update / Install**. Sau đó vào thư mục `Packages/` của dự án trống đó, chép file **`com.ptc.vuforia.engine-11.4.4.tgz`** sang thư mục `Packages/` của dự án này.

### Bước 4: Kiểm tra trước khi mở Unity
Thư mục `Packages/` phải có đủ 4 file sau:

```
Packages/
├── com.github.homuler.mediapipe-0.16.3.tgz   ← tự tải (Bước 2)
├── com.ptc.vuforia.engine-11.4.4.tgz         ← tự tải (Bước 3)
├── manifest.json                             ← có sẵn trong repo
└── packages-lock.json                        ← có sẵn trong repo
```

Có thể kiểm tra nhanh bằng PowerShell:

```powershell
Get-ChildItem Packages\*.tgz | Select-Object Name, @{n='MB';e={[math]::Round($_.Length/1MB)}}
```

> [!NOTE]
> - Các package còn lại (URP, Input System, uGUI, Timeline...) Unity sẽ **tự tải về qua Internet** theo `manifest.json` ở lần mở đầu tiên, không cần cài thủ công.
> - Vuforia License Key đã được cấu hình sẵn trong `Assets/Resources/VuforiaConfiguration.asset`. Nếu khi chạy báo lỗi license, tạo key miễn phí mới tại <https://developer.vuforia.com/license-manager> rồi dán vào **Window > Vuforia Configuration > App License Key**.
> - Model nhận diện bàn tay `hand_landmarker.task` đã có sẵn trong `Assets/StreamingAssets/`.

---

## 4. Hướng dẫn cấu hình & Build ra thiết bị Android

### Bước 1: Mở dự án và nạp Scene chính
1. Mở **Unity Hub** → nhấn **Add > Add project from disk** → chọn thư mục dự án vừa clone (ví dụ `D:\Projects\VietnameseLetterTracing_Android`).
2. Mở dự án bằng Unity `6000.6.9f1` (nếu Unity Hub báo chưa cài phiên bản này, bấm **Install Version** kèm module Android Build Support như Mục 2.1) và đợi Unity import xong tài nguyên lần đầu *(lần đầu có thể mất 10 – 20 phút do phải tạo lại thư mục `Library/`)*.
3. Trong cửa sổ **Project**, mở scene chính tại:
   `Assets/Scenes/SampleScene.unity`

### Bước 2: Chuyển nền tảng sang Android (`Build Profiles` / `Build Settings`)
1. Trên thanh menu Unity, vào **File > Build Profiles** *(hoặc **File > Build Settings**)*:
2. Chọn nền tảng **Android** ở cột bên trái:
   - Nếu bên cạnh mục Android chưa có nhãn **Active**, hãy bấm nút **Switch Platform** và đợi Unity chuyển đổi xong.
3. Kiểm tra danh sách **Scene List** (Scenes In Build):
   - Đảm bảo **`Assets/Scenes/SampleScene.unity`** đã được **tích chọn (`✓`)** (đã cấu hình sẵn trong repo).
   - Giữ trạng thái bỏ tích đối với scene mẫu không dùng (`Assets/SamplesResources/Scenes/0-Main.unity`).
4. Kiểm tra **Edit > Preferences > External Tools**:
   - Đảm bảo đã tích chọn đủ 4 mục đi kèm Unity `6000.6.9f1`: **JDK**, **Android SDK**, **Android NDK**, và **Gradle Installed with Unity (recommended)**.

### Bước 3: Kiểm tra thông số `Player Settings` cho Android
Mở **Edit > Project Settings > Player** (chọn tab biểu tượng **Android**) và kiểm tra các mục sau (dự án đã thiết lập sẵn, chỉ cần đối chiếu lại):

1. **Resolution and Presentation:**
   - `Default Orientation`: **Auto Rotation**
   - Chỉ tích chọn `Landscape Right` và `Landscape Left` (tắt `Portrait` để giữ khung ngang chuẩn cho học sinh lớp 1).
2. **Other Settings > Identification:**
   - `Override Default Package Name`: Bật tích chọn.
   - `Package Name`: Đang là `com.vuforia.engine.VuforiaEngine` *(khuyến nghị đổi thành tên riêng như `com.ar.bevuivietchu` để tránh trùng với các bài thực hành Vuforia khác trên cùng điện thoại)*.
   - `Minimum API Level`: **Android 10.0 (API level 29)**.
   - `Target API Level`: **Automatic (highest installed)**.
3. **Other Settings > Configuration *(Rất quan trọng)*:**
   - `Scripting Backend`: **IL2CPP** *(bắt buộc)*.
   - `Api Compatibility Level`: **.NET Standard 2.1** *(hoặc .NET Framework)*.
   - `Target Architectures`: Tích chọn **ARM64** *(tắt ARMv7 nếu không cần thiết; MediaPipe và Vuforia đời mới yêu cầu ARM64)*.
   - `Active Input Handling`: **Input System Package (New)** hoặc **Both**.

### Bước 4: Xuất file `.apk` và cài lên điện thoại Android

Bạn có thể chọn **1 trong 2 cách** sau:

#### Cách A: Xuất file `.apk` rồi chép sang điện thoại cài thủ công *(Dễ nhất, không cần cài Driver ADB)*
1. Vào **File > Build Profiles** (hoặc **Build Settings**), đảm bảo không tích *Export Project* và không tích *Build App Bundle (Google Play)* để Unity xuất trực tiếp ra file **`.apk`**.
2. Nhấn nút **Build**.
3. Chọn nơi lưu và đặt tên file (ví dụ: `BeVuiHocChuCai_Lop1.apk`) → nhấn **Save**.
4. Lần build `IL2CPP` đầu tiên sẽ mất khoảng **3 – 8 phút**.
5. Sau khi build xong, gửi file `BeVuiHocChuCai_Lop1.apk` sang điện thoại Android (qua cáp USB, Google Drive, Zalo...).
6. Trên điện thoại, chạm vào file `.apk` → chọn **Cài đặt** *(nếu điện thoại hỏi quyền "Cài đặt ứng dụng không rõ nguồn gốc", chọn **Cho phép**; nếu Google Play Protect hỏi ứng dụng tự phát triển chưa đăng ký Store, bấm **Chi tiết khác > Vẫn cài đặt**)*.

#### Cách B: Cắm cáp USB bấm `Build And Run` trực tiếp từ Unity
1. Trên điện thoại Android:
   - Vào **Cài đặt > Giới thiệu về điện thoại** → chạm **7 lần** vào mục **Số bản dựng (Build Number)** để mở *Tùy chọn nhà phát triển*.
   - Vào **Cài đặt > Hệ thống > Tùy chọn nhà phát triển (Developer Options)** → bật **Gỡ lỗi USB (USB Debugging)**.
2. Cắm cáp USB truyền dữ liệu nối điện thoại với máy tính → trên màn hình điện thoại hiện thông báo *"Cho phép gỡ lỗi USB?"*, tích *Luôn cho phép từ máy tính này* và bấm **Cho phép (Allow)**.
3. Trong Unity (**File > Build Profiles**), ở mục **Run Device**, bấm **Refresh** và chọn tên điện thoại Android của bạn.
4. Nhấn **Build And Run** → Unity sẽ tự biên dịch, cài APK vào máy và tự động mở ứng dụng trên điện thoại.

---

## 5. Hướng dẫn chạy và trải nghiệm trên thiết bị Android

1. **Cấp quyền Camera:** Ngay lần đầu mở ứng dụng, Android sẽ hỏi quyền truy cập máy ảnh → chọn **Trong khi dùng ứng dụng (While using the app)**.
2. **Màn hình Chờ (`BÉ VUI HỌC CHỮ CÁI LỚP 1`):**
   - Cầm ngang điện thoại, bấm nút lớn màu xanh lá **[ ▶ BẮT ĐẦU TẬP VIẾT ]**.
3. **Quét thẻ chữ & Xem mô hình 3D đổ bóng:**
   - Hướng camera vào bất kỳ thẻ nào trong **5 thẻ chữ cái (`ă`, `â`, `b`, `c`, `ơ`)** tại `Assets/DataLetter/markers/`.
   - Mô hình chữ 3D màu đỏ nổi trên mặt thẻ sẽ tự động vẽ lần lượt theo đúng thứ tự từng nét, đồng thời đổ bóng mềm xuống mặt thẻ giấy.
   - Bên cạnh thẻ giấy xuất hiện **2 nút AR 3D ngoài đời** (`XEM LẠI`, `TẬP VIẾT`) song song với các nút lớn trên màn hình:
     - Bạn có thể chạm trực tiếp lên nút trên màn hình, **hoặc** đưa bàn tay ra trước camera sau để con trỏ nhận diện đầu ngón trỏ (`#8`), di chuyển vào nút AR 3D rồi **chụm ngón trỏ với ngón cái (`Pinch-to-Click`)** để bấm nút ngoài không gian thực!
     - Bấm nút **[ ẨN NÚT ]** ở góc trên bên phải nếu muốn ẩn toàn bộ nút 2D để học sinh tương tác 100% với các nút AR 3D ngoài đời.
4. **Chọn chế độ tập viết:**
   - Bấm **[ TẬP VIẾT ]** → chọn **[ VIẾT TRÊN MÁY ]** hoặc **[ VIẾT TRÊN GIẤY ]**.
5. **Chế độ Viết trên máy:**
   - Bé dùng ngón tay đồ theo nét chữ mẫu mờ tương ứng đúng chữ vừa quét (`ă`, `â`, `b`, `c`, `ơ`) có đánh số thứ tự và mũi tên chỉ hướng trên nền vở 4 ô ly.
   - Có thể bấm **[ ẨN MẪU / HIỆN MẪU ]** để thử tự viết không nhìn mẫu, bấm **[ XÓA VIẾT LẠI ]** để làm sạch bảng, và bấm **[ HOÀN THÀNH ]** để chấm điểm.
6. **Chế độ Viết trên giấy:**
   - Lần đầu vào chế độ, hướng camera xuống mặt bàn đủ sáng và giữ máy ổn định 1–2 giây để **Vuforia Ground Plane** tự động neo cố định **3 nút AR 3D (`QUAY LẠI`, `THỬ LẠI`, `HOÀN THÀNH`)** lên mặt bàn.
   - Bé viết chữ vào vở 4 ô ly thật, căn chữ viết nằm gọn trong **khung ngắm màu xanh ở giữa màn hình**, sau đó chạm hoặc chụm tay bấm **[ HOÀN THÀNH ]** để ứng dụng tự nắn thẳng góc chụp và chấm điểm.
7. **Xem Kết quả khen thưởng:**
   - Màn hình kết quả hiển thị **Cúp vàng**, **1–3 Ngôi sao**, **Điểm `%` độ chính xác**, **ảnh đối chiếu nét viết** và **lời nhắc thứ tự/hướng kéo nét**.
   - Bấm **[ VIẾT LẠI ]** để rèn thêm chữ hiện tại hoặc **[ CHỌN CHỮ KHÁC ]** để quay ra camera quét thẻ chữ tiếp theo.

> **Nơi lưu ảnh minh chứng quá trình chấm điểm (`test_output_grade`):**
> - Khi chạy trên **Unity Editor (PC):** Lưu tại `D:\BTVN\AR\final_project\VietnameseLetterTracing_Android\test_output_grade\`.
> - Khi chạy trên **Điện thoại Android:** Tự động lưu an toàn vào bộ nhớ riêng của ứng dụng tại `/storage/emulated/0/Android/data/<PackageName>/files/test_output_grade/`.

---

## 6. Xử lý các lỗi thường gặp khi Build & Chạy Android

- **Unity báo `Cannot perform upm operation` / `Package ... could not be found` / mở vào *Safe Mode* ngay lần đầu:**
  - Thiếu hoặc sai tên file `.tgz` trong `Packages/`. Bấm **Ignore / Exit Safe Mode**, đóng Unity, chép đủ 2 file theo [Mục 3](#3-tải-dự-án-về-máy--bổ-sung-các-gói-bắt-buộc) rồi mở lại dự án.
- **Lỗi `Script missing` / màn hình hồng (pink) sau khi mở dự án:**
  - Đợi Unity import xong hoàn toàn; nếu vẫn lỗi, đóng Unity, xóa thư mục `Library/` trong dự án và mở lại để Unity tạo lại cache.

- **Màn hình đen sau khi mở ứng dụng trên điện thoại:**
  - Kiểm tra lại quyền Camera trong *Cài đặt điện thoại > Ứng dụng > LetterTracingAR > Quyền > Máy ảnh > Cho phép*.
- **Không tự động hiện 3 nút AR trên mặt bàn ở chế độ *Viết trên giấy*:**
  - Đảm bảo điện thoại đã cài **Google Play Services for AR** từ CH Play, mặt bàn có vân/họa tiết tự nhiên (tránh mặt kính trong suốt hoặc mặt bàn trắng trơn lóa sáng) và lia nhẹ điện thoại nhìn nghiêng xuống mặt bàn cách khoảng 35–50 cm. Bạn vẫn luôn có thể bấm 3 nút 2D ở đáy màn hình để chụp và chấm điểm bình thường.
- **Lỗi `SDK / NDK not found` hoặc `Gradle build failed` khi bấm Build:**
  - Vào **Edit > Preferences > External Tools** trong Unity, tích chọn đủ các ô **JDK / Android SDK / Android NDK / Gradle Installed with Unity (recommended)**.
- **Lỗi `CMake / Ninja / NDK path mismatch` khi pull sang máy mới (ổ cài Unity khác nhau):**
  - Đóng Unity, xóa thư mục `.utmp/` (và `Library/Bee/` nếu cần) ngay tại thư mục gốc dự án, sau đó mở lại Unity và bấm **Build** để Unity tự sinh lại đường dẫn NDK/CMake đúng theo máy của bạn.
- **Con trỏ bàn tay Hand Tracking bị ngược chiều khi test bằng Webcam trên PC:**
  - Chọn đối tượng `PracticeFlowController` khi đang chạy (hoặc cấu hình trên `MediaPipeVuforiaHandTracker`) và bật/tắt tùy chọn `Mirror Horizontal` nếu dùng webcam gương phía trước.
