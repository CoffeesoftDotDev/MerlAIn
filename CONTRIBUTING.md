# Contributing to MerlAIn

Thanks for your interest. The full guide is in
[docs/contributing.md](docs/contributing.md) and on the
[documentation site](https://coffeesoftdotdev.github.io/MerlAIn/contributing.html).

MerlAIn is modular: say whether your change concerns **MerlAIn Core** (the mandatory base) or
**MerlAIn Grimoire** (the rulebook module), and update that module's documentation.

## Quick start

```sh
git clone https://github.com/CoffeesoftDotDev/MerlAIn.git
cd MerlAIn
cp .env.example .env        # replace every placeholder
docker compose up --build -d
docker compose exec app dotnet MerlAIn.Api.dll --admin-setup --username mj
```

Then open <http://localhost:5080>. For the development server and tests, see
[docs/development.md](docs/development.md).

## Before opening a pull request

```sh
dotnet test tests/MerlAIn.Api.Tests/MerlAIn.Api.Tests.csproj --configuration Release
cd web && npm ci && npm test && npm run lint && npm run build
```

Never commit secrets, personal data or rulebook content.
