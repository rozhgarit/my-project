# سترایک باوڵنگ / سترايك بولينج (Strike Bowling)

A complete full-stack bowling lane reservation website built with **ASP.NET Core 10** and a real **SQLite** database (`data/bowling.db`). It runs on Windows, Linux, and macOS.

## Features
- **8 Bowling Lanes** (Standard, Family, VIP) with interactive top-down alley map
- **5,000 IQD per person** live pricing calculator (editable in Admin Settings)
- **Languages**: **Badini Kurdish (بادینی)** default + **Arabic (العربية)** switcher (both full RTL)
- **Themes**: **Dark Mode** & **Light Mode** toggle (saved in `localStorage`)
- **Real SQLite Database** (`data/bowling.db`): automatically created and seeded on first startup using the host OS SQLite library (zero external NuGet downloads required)
- **Atomic Double-Booking Prevention**: SQL `BEGIN IMMEDIATE` transaction blocks two people from booking the same lane & time slot
- **My Booking Lookup**: Find and cancel bookings by booking code (`SB-XXXX`) or phone number
- **Admin Dashboard**: Protected by PIN (default: `1234`), with daily KPIs, bookings table (check-in / complete / cancel / delete), 8-lane management, and live settings editor
- **Standalone SQL Scripts** in `database-sql/`:
  - `schema_sqlite.sql` — SQLite schema & seed reference
  - `schema_mysql.sql` — MySQL 8.0 schema & seed script (ready to run in MySQL Workbench)

## How to Run
Double-click `start.bat`, or run in PowerShell:
```powershell
dotnet run --urls "http://localhost:5055"
```
Then open: `http://localhost:5055`

> Do not open `wwwroot/index.html` by double-clicking it. The page uses the
> backend routes such as `/api/availability` and `/api/bookings`; those only
> exist when the ASP.NET Core server is running. `start.bat` starts that server,
> waits for it to become available, and then opens the connected application.

### Previewing the frontend from an editor

The normal, recommended address is `http://localhost:5055`. If you deliberately
use a local static preview server such as VS Code Live Server, first run
`start.bat`, then append this to the preview URL:

```text
?api=http://localhost:5055
```

For example: `http://127.0.0.1:5500/wwwroot/index.html?api=http://localhost:5055`.

## Deployment

The application supports Windows, Linux, and macOS. It needs the **.NET 10 ASP.NET Core runtime** and an OS SQLite library. Windows already includes `winsqlite3.dll`; on Debian/Ubuntu install `libsqlite3-0`.

Publish a Release build and deploy the resulting directory:

```powershell
dotnet publish -c Release -o publish
```

For IIS on Windows, install the ASP.NET Core Hosting Bundle for .NET 10. For Linux, run the published app with `dotnet StrikeBowling.dll` behind a reverse proxy, or use the included Dockerfile.

- By default, the database is created at `data/bowling.db` under the app's content root. On hosts where the deployment directory is read-only or temporary, set `BOWLING_DB_PATH` to an absolute path in persistent, writable storage (for example `/var/lib/strike-bowling/bowling.db`).
- Set `ADMIN_PIN` to a non-default value in the host's environment before starting the app. It takes precedence over the PIN stored in the database each time the app starts.
- Sample bookings are disabled outside Development. Set `SEED_SAMPLE_BOOKINGS=true` only when you intentionally want demo bookings in the database.
- Use a single app instance when storing data in the local SQLite file; do not place the database on ephemeral storage. A load-balanced deployment needs a shared database service rather than SQLite.

### Docker

The Docker image persists data through `/app/data`. Build and run it with:

```powershell
docker build -t strike-bowling .
docker run -d --name strike-bowling -p 8080:8080 -e ADMIN_PIN=replace-this -v strike-bowling-data:/app/data strike-bowling
```

Open `http://localhost:8080/health` to verify the deployment.

## Default Admin Login
- Open the separate Admin Dashboard page at `http://localhost:5055/admin` (or `/admin.html`)
- Default PIN: `1234` for local use (can be overridden with the `ADMIN_PIN` environment variable or changed in the configured SQLite database)

## API Endpoints
| Method | Endpoint | Description |
|--------|----------|-------------|
| `GET` | `/api/health` | Application and database engine status |
| `GET` | `/api/settings` | Venue name, hours, address, phone, price per person |
| `GET` | `/api/lanes` | List all 8 bowling lanes |
| `GET` | `/api/availability?date=YYYY-MM-DD&startTime=HH:00` | Slot and lane availability |
| `POST` | `/api/bookings` | Create a booking (transactional conflict check) |
| `GET` | `/api/bookings/lookup?q=CODE_OR_PHONE` | Lookup booking(s) |
| `POST` | `/api/bookings/{code}/cancel` | Cancel booking by code |
| `POST` | `/api/admin/login` | Admin PIN login (`X-Admin-Token`) |
| `GET` | `/api/admin/stats?date=YYYY-MM-DD` | Daily KPIs |
| `GET` | `/api/admin/bookings` | Filtered bookings list |
| `PATCH` | `/api/admin/bookings/{id}/status` | Update booking status |
| `DELETE` | `/api/admin/bookings/{id}` | Delete booking record |
| `PUT` | `/api/admin/lanes/{id}` | Update lane info / maintenance state |
| `PUT` | `/api/admin/settings` | Update pricing, hours, venue info |
