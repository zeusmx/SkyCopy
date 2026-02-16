#!/bin/bash
set -e

echo "========================================="
echo " SkyCopy — Build Standalone App"
echo "========================================="
echo ""

echo "[1/2] Publishing self-contained single-file exe..."
dotnet publish SkyCopy.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true --nologo

PUBLISH_DIR="bin/Release/net8.0-windows/win-x64/publish"
EXE_PATH="$PUBLISH_DIR/SkyCopy.exe"

echo ""
echo "[2/2] Verifying output..."
if [ -f "$EXE_PATH" ]; then
    SIZE=$(du -h "$EXE_PATH" | cut -f1)
    echo "✅ Standalone exe created: $EXE_PATH ($SIZE)"
else
    echo "❌ Build failed — exe not found at $EXE_PATH"
    exit 1
fi

echo ""
echo "========================================="
echo " Copy SkyCopy.exe to any Windows x64"
echo " machine — no .NET install required."
echo "========================================="
