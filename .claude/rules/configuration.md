---
paths:
  - "**/appsettings*.json"
  - "**/launchSettings.json"
  - "**/*.csproj"
  - "**/Directory.*.props"
  - "**/global.json"
  - "**/docker-compose*.yml"
  - "**/docker-compose*.yaml"
  - "**/compose*.yml"
  - "**/compose*.yaml"
  - "**/.env.example"
  - "frontend/package.json"
  - "frontend/vite.config.ts"
  - "frontend/tsconfig*.json"
---

# Configuration

- Never put a real password, token, signing key or connection string with a password in a tracked file. Read them from environment variables.
- List every required variable in `.env.example` with a placeholder value and a short comment. `.env` stays untracked.
- Fail at startup with a clear message when a required setting is missing or invalid.
- Create seeded development accounts only in the Development environment.
- Use stable package versions that support .NET 10, and keep related packages on the same version.
- Keep `package-lock.json` in step with `package.json`.
- Pin container images to a major version, not `latest`.
- Do not change ports, target frameworks or the SDK version unless the increment requires it.
- Update `README.md` when a setup step, command or variable changes.
