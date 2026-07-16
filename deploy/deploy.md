# Deploy the Seismic API — VPS + systemd + Caddy

Always-on backend for the demo: no cold start, the hazard cache is warmed on startup, auto-HTTPS.
Works on any Linux VPS. A **free, always-on** option (Oracle Cloud Always Free) is called out below.

The published app is **self-contained** — the server needs **no .NET runtime installed**.

---

## 0. Pick the machine

| Option | Cost | Arch → RID | Notes |
|---|---|---|---|
| **Oracle Cloud Always Free** ⭐ | €0 forever | ARM (Ampere A1) → `linux-arm64` | Always-on, 517 MB DB fits easily. Card needed for verification (no charge). |
| Hetzner CX22 | ~€4/mo | x86 → `linux-x64` | Simple, reliable. |
| DigitalOcean droplet | ~$6/mo | x86 → `linux-x64` | Free via GitHub Student Pack credits. |

Use Ubuntu 22.04/24.04. Below, `SERVER` = the VM's IP or hostname, `USER` = your ssh user
(`ubuntu` on most, `opc` on Oracle).

---

## 1. Build locally (self-contained)

From the `Server/` directory on your Mac:

```bash
./deploy/publish.sh linux-x64      # Hetzner / DigitalOcean
# ./deploy/publish.sh linux-arm64  # Oracle Ampere (ARM)
```

Output: `publish/<rid>/` (contains `Seismic.Api`, `appsettings.json`, `libe_sqlite3.so`, …).

---

## 2. Copy the app + database to the server

The database is **not** bundled — ship it separately (it's your real 517 MB `earthquakes.db`,
the one from `~/Library/Application Support/DefaultCompany/Earth/earthquakes.db`, already sitting
next to the API at `Server/Seismic.Api/earthquakes.db`).

```bash
# app
ssh $USER@$SERVER 'sudo mkdir -p /opt/seismic && sudo chown $USER /opt/seismic'
scp -r publish/linux-x64/*        $USER@$SERVER:/opt/seismic/

# deploy configs (systemd unit + Caddyfile) — kept in /opt/seismic for reference
scp deploy/seismic-api.service    $USER@$SERVER:/opt/seismic/
scp deploy/Caddyfile              $USER@$SERVER:/opt/seismic/

# database (large — one-time upload, a few minutes)
scp Seismic.Api/earthquakes.db    $USER@$SERVER:/opt/seismic/earthquakes.db
```

---

## 3. Create the service user + install the unit

On the server:

```bash
sudo useradd -r -s /usr/sbin/nologin seismic || true
sudo chmod +x /opt/seismic/Seismic.Api

# install the systemd unit (uploaded to /opt/seismic in step 2)
sudo cp /opt/seismic/seismic-api.service /etc/systemd/system/seismic-api.service
sudo chown -R seismic:seismic /opt/seismic

sudo systemctl daemon-reload
sudo systemctl enable --now seismic-api
sudo systemctl status seismic-api --no-pager
```

Watch it warm the hazard cache (~40 s on first start):

```bash
journalctl -u seismic-api -f
# ... "Warming hazard cache ..." -> "Hazard cache warm: 1455 cells ..."
```

Local check on the server:

```bash
curl -s http://127.0.0.1:5200/api/health
# {"status":"ok","eventsCount":1988438,"hazardWarm":true,...}
```

---

## 4. HTTPS with Caddy

```bash
sudo apt install -y debian-keyring debian-archive-keyring apt-transport-https curl
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/gpg.key' | sudo gpg --dearmor -o /usr/share/keyrings/caddy-stable-archive-keyring.gpg
curl -1sLf 'https://dl.cloudsmith.io/public/caddy/stable/debian.deb.txt' | sudo tee /etc/apt/sources.list.d/caddy-stable.list
sudo apt update && sudo apt install -y caddy
```

Point a domain (or a free **DuckDNS** subdomain) at `$SERVER`, put it in the `Caddyfile`
(replace `seismic.example.com`), then:

```bash
sudo cp /opt/seismic/Caddyfile /etc/caddy/Caddyfile   # then edit the domain
sudo nano /etc/caddy/Caddyfile
sudo systemctl reload caddy
```

Open the firewall / cloud security list for **80 + 443** (Oracle: add ingress rules in the VCN;
Hetzner/DO: `sudo ufw allow 80,443/tcp`).

Verify from your Mac:

```bash
curl -s https://seismic.example.com/api/health
```

> **No domain / desktop-only client?** Skip Caddy: set `ASPNETCORE_URLS=http://0.0.0.0:5200`
> in the unit, open port 5200, and use `http://$SERVER:5200` in the client. WebGL needs the
> HTTPS path above.

---

## 5. Point Unity at the server

In `Assets/Resources/BackendConfig.asset`:
- `Use Remote` = **on**
- `Api Base Url` = `https://seismic.example.com` (or `http://$SERVER:5200`)

CORS is already open for any origin, so a WebGL build on github.io works out of the box. To lock it
down later, set `Seismic:CorsOrigins` in `appsettings.json` to your client's origin(s) and restart.

---

## Updating after a code change

```bash
# local
./deploy/publish.sh linux-x64
scp -r publish/linux-x64/* $USER@$SERVER:/opt/seismic/
# server
sudo systemctl restart seismic-api
```

The DB doesn't need re-uploading unless it changed.

---

## Troubleshooting

- **`hazardWarm:false` for a while** — normal; the first hazard compute takes ~40 s (warm-up).
- **502 from Caddy** — the service isn't up: `journalctl -u seismic-api -e`.
- **`SQLite ... unable to open database file`** — check `/opt/seismic/earthquakes.db` exists and is
  owned by `seismic`; the path is resolved relative to the app folder.
- **Slow first `/api/backtest`** — expected (~30 s compute, then cached per `target+splitYear`).
