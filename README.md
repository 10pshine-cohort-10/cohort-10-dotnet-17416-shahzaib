# Task Management Tool

Cohort 10, .NET Fullstack (.NET + ReactJS) assignment for Shahzaib Ahmad.

A web-based task manager: ASP.NET Core (.NET 10) Web API, React, Entity Framework Core,
SQL Server, Serilog, SignalR and xUnit.

## Run it locally

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Node.js 22.12.0 or newer.

In the Development environment the API uses a SQLite file, so no database server is needed.

```powershell
# Terminal 1: API on http://localhost:5023
$env:Seed__AdminEmail = 'admin@example.com'      # optional: creates the first administrator
$env:Seed__AdminPassword = '<choose a password>'
dotnet run --project src/TaskManager.Api

# Terminal 2: React app on http://localhost:5173
cd client
npm install
npm run dev
```

Open http://localhost:5173. Accounts created through Sign Up are regular users.

## Use SQL Server

SQL Server is the default outside Development. Set the connection string and, if you are running
in Development, switch the provider:

```powershell
$env:Database__Provider = 'SqlServer'
$env:ConnectionStrings__Default = 'Server=localhost\SQLEXPRESS;Database=TaskManager;Trusted_Connection=True;TrustServerCertificate=True'
dotnet run --project src/TaskManager.Api
```

Migrations are applied at startup. `database/schema.sql` is the same schema as an idempotent script.
After changing the model:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/TaskManager.Api -o Data/Migrations -- --environment Production --Jwt:Key=design-time-only-key-0123456789-abcdef
```

The SQLite file is created from the model and is not migrated: delete `taskmanager.db` after a model change.

## Configuration

| Setting | Purpose |
|---|---|
| `Database:Provider` | `SqlServer` or `Sqlite` |
| `ConnectionStrings:Default` | Database connection |
| `Jwt:Key` | Token signing key, 32+ characters. **Required outside Development.** |
| `Jwt:ExpiryMinutes` | Token lifetime (default 60) |
| `Seed:AdminEmail`, `Seed:AdminPassword` | Creates an administrator at startup if the email is unused |
| `RateLimiting:AuthPermitsPerMinute` | Sign-up and login attempts per IP (default 20) |

As environment variables, replace `:` with `__`. Do not commit secrets.

`./scripts/publish.ps1` builds one deployable folder with the React app served by the API.

## Roles and access

| Action | User | Admin |
|---|---|---|
| See and edit tasks | Ones they created or are assigned to | All |
| Delete or reassign a task | Ones they created | All |
| Dashboard counts | Their tasks | All tasks |
| Manage user roles and add categories | No | Yes |

Changing a role takes effect immediately: that user has to log in again.

## Database schema

- **Users**: name, unique email, password hash, role
- **Categories**: unique name (seeded: Work, Personal, Learning)
- **Tasks**: title, description, status, priority, due date, category, creator, assignee, timestamps

## API

| Method and path | Purpose |
|---|---|
| `POST /api/auth/register`, `POST /api/auth/login` | Get a token |
| `GET /api/users/me` | Profile |
| `GET /api/users/assignable` | Names for the assignee list |
| `GET /api/users`, `PUT /api/users/{id}/role` | Admin only |
| `GET /api/tasks` | `search`, `status`, `priority`, `categoryId`, `assignedToId`, `page`, `pageSize` |
| `GET, PUT, DELETE /api/tasks/{id}`, `POST /api/tasks` | Task CRUD |
| `GET /api/tasks/export`, `POST /api/tasks/import` | JSON file, up to 500 tasks |
| `GET /api/dashboard` | Counts by status |
| `GET /api/categories`, `POST /api/categories` | Creating is admin only |
| `/hubs/tasks` | SignalR: `taskChanged` events |
| `GET /health` | Is the API up and the database reachable |

Errors are returned as Problem Details (`application/problem+json`).

## Logging and error handling

Serilog writes to the console and to daily files in `logs/`: requests, registrations, logins,
failed logins, task changes, role changes and unhandled exceptions. Passwords and tokens are not logged.
A global exception handler hides internal details from clients.

## Tests and code quality

```powershell
dotnet test              # service, data access and HTTP endpoint tests
npm --prefix client run lint
```

For SonarQube (needs a server, for example `docker compose -f docker-compose.sonar.yml up -d`,
and Java 17 or newer for the scanner):

```powershell
$env:SONAR_TOKEN = '<token from the SonarQube UI>'
./scripts/sonar.ps1
```

C# rules are set in `.editorconfig` and JavaScript rules in `client/eslint.config.js`
(ESLint with the SonarJS rules). Server-side quality profiles are managed in the SonarQube UI.

## Git workflow

`main` stays releasable. Work on `feature/<name>` or `fix/<name>` branches and merge with
`git merge --no-ff` (or a pull request) after the tests and lint pass.
