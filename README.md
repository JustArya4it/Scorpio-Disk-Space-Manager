<div align="center">

<img src="brand_assets/banners/scorpio_web_banner_1920x640.png" alt="Scorpio Disk Space Manager Banner" width="100%" />

# Scorpio Disk Space Manager

**A fast, WinDirStat-inspired Windows desktop app to analyze and visualize disk space usage.**

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/WPF-Windows-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![C#](https://img.shields.io/badge/C%23-MVVM-239120?style=for-the-badge&logo=csharp&logoColor=white)
![Platform](https://img.shields.io/badge/Platform-Win--x64-00A4EF?style=for-the-badge&logo=windows11&logoColor=white)

</div>

---

## ✨ Features

- 💽 **Drive / Partition Overview:** Lists all available drives with total, used, and free space, visual progress bars, file system type, and labels.
- ⚡ **Cached Scans & Fresh Rescans:** Double-click a drive card to reopen its cached scan instantly, or click **Scan Drive** to reset and run a fresh scan.
- 🧭 **Three-Pane Synchronized Analysis View:**
  - 🌳 **Directory Tree:** Virtualized, expandable tree sorted by size descending.
  - 🧩 **File Extension List:** Summary table with color swatches — click an extension to highlight matching files in the treemap.
  - 🗺️ **Interactive Cushion Treemap:** Squarified treemap using `DrawingVisual` with nested folder borders, hover tooltips, click-to-select, double-click drill-down, and optional Free/Unknown space visualization.
- 🧹 **Cleanup & Navigation Actions:** Open in Explorer, Open PowerShell here, Copy path, Move to Recycle Bin, Permanently Delete, Rescan folder, Breadcrumb navigation, and Back button.
- 🎨 **Light & Dark Themes:** Toggleable UI themes with resizable `GridSplitter` panes.

---

## 🛠️ Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Framework** | .NET 8 (`net8.0-windows`) |
| **UI** | WPF (Windows Presentation Foundation) |
| **Architecture** | MVVM (`CommunityToolkit.Mvvm`) |
| **Visualization** | Custom `DrawingVisual` Cushion Treemap |

---

## 🚀 Build & Run

```powershell
dotnet restore
dotnet build
dotnet run
```

## 📦 Publish Standalone `.exe`

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Your standalone executable will be generated at:
`publish\ScorpioDiskSpaceManager.exe`

---

<div align="center">

Made with ❤️ by **JustArya4it**

</div>
