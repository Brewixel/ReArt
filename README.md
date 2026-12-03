# ReArt

ReArt is a web app where digital artists can share their work and get feedback. Users can publish posts with images, browse the feed, like posts, and leave comments that appear in real time.

The repository contains one ASP.NET Core API and two web clients.

| Component | Stack | What it does |
| --- | --- | --- |
| [API](API/) | ASP.NET Core 8, EF Core, SQLite, MediatR, SignalR | Provides JWT authentication, posts, user profiles, likes, and real-time comments |
| [React client](clients/react/) | React, TypeScript, MobX, Vite | The main client. Supports sign-up, sign-in, browsing the feed, publishing and editing posts, viewing profiles, liking posts, and commenting |
| [Angular client](clients/angular/) | Angular, TypeScript, RxJS | Supports sign-up, sign-in, browsing the feed, and viewing individual posts |

The API uses <ins>cursor-based pagination</ins> for the feed, and both clients load the next page as you scroll.

HTTP controllers and the SignalR hub pass commands and queries to [MediatR handlers](Application/) organized by feature.

## Try the demo

In `Development`, the API applies migrations at startup. If the users and posts tables are both empty, it creates 100 demo accounts. Each account has 5–100 posts that share a pool of 47 images. Each post has 2–100 likes from distinct demo accounts.

Sign in with `reart.demo.alex@example.test`, `reart.demo.mira@example.test`, `reart.demo.sam@example.test`, or any numbered account from `reart.demo.004@example.test` through `reart.demo.100@example.test`. All demo accounts use the password `ReArtDemo2026!`.

1. Sign up or sign in to the React client and publish a post with an image.
2. Open the same post in a second browser tab.
3. Submit a comment in the first tab. The comment appears in the second tab without a page refresh.

To see pagination, use a fresh local database and open the React feed after signing in. Scroll toward the bottom to load more posts. In your browser's Network tab, look for follow-up `GET /api/posts` requests with a `cursor` parameter.

## Run locally

You'll need the .NET 8 SDK and Node.js 22 with npm. If you don't already have the [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet) version 8.x, install it with the following command.

```sh
dotnet tool install --global dotnet-ef --version 8.0.8
```

### Start the API

From the repository root, apply the migrations to create the local SQLite database, then start the API.

```sh
cd API
dotnet ef database update --project ../Persistance --startup-project .
dotnet run --launch-profile http
```

The API listens at `http://localhost:5010`. Open [Swagger UI](http://localhost:5010/swagger) to explore the HTTP endpoints.

### Start the React client

Open a separate terminal at the repository root.

```sh
cd clients/react
npm ci
npm run dev
```

Open [http://localhost:3000](http://localhost:3000).

### Start the Angular client

To try the Angular client, open another terminal at the repository root.

```sh
cd clients/angular
npm ci
npm start
```

Open [http://localhost:4200](http://localhost:4200). Both clients can run at the same time and use the same API.

## Run the API tests

Run this command from the repository root.

```sh
dotnet test ReArt.sln
```

## Project background

ReArt builds on [Artbuk](https://github.com/Brewixel/Artbuk), my original graduation project.
