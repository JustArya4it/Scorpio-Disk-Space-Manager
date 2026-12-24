# Scorpio Disk Space Manager

A fast, WinDirStat-inspired Windows desktop application built with **.NET 8**, **WPF**, and **MVVM** (`CommunityToolkit.Mvvm`) to analyze and visualize disk space usage by partition, folder, and file extension.

## Features
- **Drive / Partition Overview:** Lists all available drives with total, used, and free space, progress bars, file system type, and labels.
- **Cached Scans:** Double-click a drive card to reopen its cached scan instantly, or click **Scan Drive** to reset and run a fresh scan.
- **Three-Pane Synchronized Analysis View:**
  - **Directory Tree:** Virtualized, expandable tree sorted by size descending.
  - **File Extension List:** Summary table with color swatches; clicking highlights matching files in the treemap.
  - **Interactive Cushion Treemap:** Squarified treemap using `DrawingVisual` with nested folder borders, hover tooltips, click-to-select, double-click drill-down, and optional Free/Unknown space visualization.
- **Cleanup & Navigation Actions:** Open in Explorer, Open PowerShell here, Copy path, Move to Recycle Bin, Permanently Delete, Rescan folder, Breadcrumb navigation, and Back button.
- **Light & Dark Themes:** Toggleable UI themes with resizable `GridSplitter` panes.

## Build & Run
```powershell
dotnet restore
dotnet build
dotnet run
```

## Publish Standalone `.exe`
```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```
