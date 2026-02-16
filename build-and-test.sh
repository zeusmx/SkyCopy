#!/bin/bash
set -e

echo "========================================="
echo " SkyCopy — Build & Run Unit Tests"
echo "========================================="
echo ""

echo "[1/3] Building main project..."
dotnet build SkyCopy.csproj -c Release --nologo -v q

echo ""
echo "[2/3] Building test project..."
dotnet build SkyCopy.Tests/SkyCopy.Tests.csproj -c Release --nologo -v q

echo ""
echo "[3/3] Running tests..."
dotnet test SkyCopy.Tests/SkyCopy.Tests.csproj -c Release --no-build --nologo

echo ""
echo "========================================="
echo " ✅ Build & tests completed successfully"
echo "========================================="
