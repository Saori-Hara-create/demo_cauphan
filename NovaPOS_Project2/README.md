# NovaPOS Retail Terminal — Project 2 Độc lập (Tái sử dụng Cấu phần Hộp đen)

Dự án **NovaPOS** là một **Solution .NET 9 hoàn toàn tách biệt** (`NovaPOS.sln`) khỏi Project 1 (`SmartShopCOP.sln`), được thiết kế theo phong cách **Modern Retail POS** (Light Mint/Emerald + Coral Orange CTA) nhằm chứng minh nguyên lý cốt lõi của **Lập trình hướng cấu phần (COP)**:

- **0% mã nguồn `.cs` từ Project 1:** `NovaPOS.Web.csproj` không có bất kỳ `<ProjectReference>` nào tới mã nguồn của 8 cấu phần.
- **100% tái sử dụng nhị phân hộp đen (Black-Box Binary Reuse):** Chỉ tham chiếu tệp nhị phân `libs/COP.Contracts.dll`, `libs/COP.Container.dll` và nạp động **đúng 8 tệp `plugins/Component.*.dll`** tại thời gian chạy.
- **Chạy độc lập 1-click:** Nhấp đúp `Chay_NovaPOS.bat` để chạy trên cổng `http://localhost:5299` (có thể chạy song song cùng lúc với Project 1 ở cổng `http://localhost:5188`).
- **Bản Web Demo trực tuyến:** https://saori-hara-create.github.io/demo_cauphan/pos.html
