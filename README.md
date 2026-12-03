# ReArt

**ReArt** - Социальная сеть для цифровых художников с возможностью создать портфолио работ и получать обратную связь. Это прокаченная версия [дипломной работы](https://github.com/SameGoone/Artbuk), переписанная с применением современных паттернов и технологий.

В репозитории находятся [API на ASP.NET Core](API/), [клиент на React](clients/react/) и [клиент на Angular](clients/angular/). Оба клиента работают с одним API.

Проект построен на **Clean Architecture** с применением паттерна **Mediator**.

**Стек**: ASP.Net, Entity Framework, SignalR, JWT-аутентификация, xUnit, Moq

## Локальный запуск

Понадобятся .NET 8 SDK и Node.js 22 с npm. Для новой базы SQLite установи [инструмент `dotnet-ef` версии 8.x](https://learn.microsoft.com/ef/core/cli/dotnet) и примени миграции из каталога `API`:

```powershell
cd API
dotnet ef database update --project ../Persistance --startup-project .
dotnet run
```

API будет доступен по адресу `http://localhost:5010`. В отдельных терминалах из корня репозитория можно запустить любой клиент или оба сразу.

**React** — `http://localhost:3000`

```powershell
cd clients/react
npm ci
npm run dev
```

**Angular** — `http://localhost:4200`

```powershell
cd clients/angular
npm ci
npm start
```
