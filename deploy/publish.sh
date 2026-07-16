#!/usr/bin/env bash
#
# Builds a self-contained Seismic.Api (no .NET runtime needed on the server).
# Run from the Server/ directory:  ./deploy/publish.sh [RID]
#   RID = linux-x64   (default; Hetzner / DigitalOcean / most VPS)
#       = linux-arm64 (Oracle Cloud Always Free — Ampere A1 / any ARM VM)
#
set -euo pipefail

RID="${1:-linux-x64}"
OUT="publish/${RID}"

echo "==> Publishing Seismic.Api (self-contained, ${RID}) -> ${OUT}"
dotnet publish Seismic.Api/Seismic.Api.csproj \
  -c Release \
  -r "${RID}" \
  --self-contained true \
  -p:PublishSingleFile=false \
  -o "${OUT}"

echo
echo "==> Done. Server binary: ${OUT}/Seismic.Api"
echo "    Ship the whole '${OUT}/' folder + your earthquakes.db to the server."
echo "    (The DB is NOT bundled — copy it separately; see deploy/deploy.md.)"
