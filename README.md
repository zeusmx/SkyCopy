# SkyCopy ✈ — Skydive Video Organizer

A Windows desktop app for skydivers to quickly copy and organize jump videos from SD cards.

## How It Works

1. **Insert SD card** — SkyCopy auto-detects removable drives and shows the file tree
2. **Fill in the fields:**
   - **Date** — Pre-filled with today's date (MM-dd-yyyy)
   - **Jump Number** — The jump number for the current load
   - **Diver** — The diver's name (used as the filename)
3. **Select a video** and click **Download**
4. The video is copied to: `Desktop/<Date>/Jump<Number>/<Diver>.<ext>`

Fields persist while the app is running, so you can swap SD cards and just change the Diver name to quickly copy each diver's video.

## Folder Structure Example

```
Desktop/
└── 02-16-2026/
    ├── Jump1/
    │   ├── Alice.mp4
    │   ├── Bob.mp4
    │   └── Charlie.mp4
    └── Jump2/
        ├── Alice.mp4
        └── Bob.mp4
```

## Build

Requires [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
dotnet build -c Release
```

The executable will be at `bin\Release\net8.0-windows\SkyCopy.exe`.

### Self-Contained Publish (no .NET required on target machine)

```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## License

MIT
