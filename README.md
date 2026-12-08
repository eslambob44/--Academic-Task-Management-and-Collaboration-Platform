# Academic Task Management and Collaboration Platform

## Project Structure

```
├── front-end/           # Static HTML/CSS/JS frontend (no build step)
│   ├── index.html       # Login page
│   ├── *.html           # 28 role-based pages
│   ├── js/              # JavaScript modules
│   │   ├── config.js    # API base URL configuration (load first)
│   │   ├── api-core.js  # Core HTTP layer
│   │   └── ...
│   └── css/             # Design system stylesheets
│
├── Backend/
│   ├── api-layer/       # ASP.NET Core 9 Web API
│   │   ├── Program.cs   # Entry point, DI, middleware
│   │   ├── Dockerfile   # Container build
│   │   ├── appsettings.json
│   │   └── appsettings.Production.json
│   ├── Business-Layer/  # Business logic, services, validators
│   ├── DataAccess-Layer/ # EF Core, repositories, entities
│   └── Test-Layer/      # xUnit + NSubstitute tests
│
├── docker-compose.yml   # Full stack: API + SQL Server + Caddy
├── Caddyfile           # Reverse proxy with auto-HTTPS
├── .env.example        # Environment variables template
└── .dockerignore
```

## Quick Start (Local Development)

### Backend
```bash
cd Backend/api-layer
dotnet run
# API runs at https://localhost:7062
```

### Frontend
```bash
cd front-end
# Serve with any static server (e.g., VS Code Live Server, Python http.server)
# Access at http://127.0.0.1:5500
```

## Production Deployment (AWS Free Tier)

### Prerequisites
- AWS Account (12-month Free Tier)
- Domain name (optional, for HTTPS)
- Google Cloud Project with Drive API enabled
- SMTP credentials (Gmail App Password, SendGrid, etc.)

### 1. Prepare Environment
```bash
cp .env.example .env
# Edit .env with your production values
```

### 2. Build & Deploy to EC2
```bash
# On EC2 (Amazon Linux 2023, t3.micro)
sudo dnf update -y && sudo dnf install -y docker git
sudo systemctl enable --now docker
sudo usermod -aG docker ec2-user
# Reconnect session, then:
git clone <your-repo>
cd <your-repo>
docker-compose up -d --build
docker-compose exec api dotnet ef database update
```

### 3. Configure DNS (if using domain)
Point `yourdomain.com` and `api.yourdomain.com` to EC2 public IP.
Caddy will automatically provision Let's Encrypt certificates.

### 4. Access
- Frontend: `https://yourdomain.com`
- API: `https://api.yourdomain.com/swagger`

## Configuration

### Frontend (`front-end/js/config.js`)
The API base URL is configured via:
1. `<meta name="api-base-url" content="https://api.yourdomain.com">` in HTML
2. `window.API_BASE_URL` set before loading scripts
3. Falls back to `https://localhost:7062`

### Backend (Environment Variables)
All production secrets come from `.env`:
- `JWT_KEY` - 64+ char signing key
- `SMTP_*` - Email settings
- `GDRIVE_*` - Google Drive API
- `ADMIN_EMAIL` - Initial admin account
- `RESET_HMAC_KEY` - Password reset security
- `DOMAIN` - Public domain for email links

## Branches

- `main` - Local development version (localhost URLs)
- `host` - Production-ready version (configurable URLs, Docker, Caddy)

## License
Student project for academic demonstration.