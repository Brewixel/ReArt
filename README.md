# ReArt

ReArt is a web app for digital artists to publish and share their work. It has an ASP.NET Core API, React and Angular clients, and real-time comments over SignalR.

## Backend improvements

### Feed query optimization

EF Core's `Include` on the likes collection produced a SQL result row for each like, repeating the post's Base64 image in each row. The DTO projection returns one row per post and uses SQL `COUNT` and `EXISTS` to compute the like count and whether the current user liked the post. The feed and post details now share the same projection. [Feed projection (`6a037ff`)](https://github.com/Brewixel/ReArt/commit/6a037ff51d2b7d856b74a57e7ae8fad4c6ec9b27) · [Shared projection (`94a4091`)](https://github.com/Brewixel/ReArt/commit/94a4091eee2b23d34f6f4862ba9f2f545224577a)

| Metric | Before | After |
| --- | ---: | ---: |
| Mean elapsed time | 11,776 ms | 772 ms |
| Median elapsed time | 10,973 ms | 642 ms |
| SQL result rows | 806 | 21 |
| SQL result exported as JSON | 499.2 MiB | 22.4 MiB |

The comparison used local SQLite with the same seed data and three runs per version. Both queries returned the same posts in the same order and used `LIMIT 21` for a 20-post page plus one row to detect the next page. Cursor pagination was already in place in both versions. The sizes are for the SQL result exported as JSON, and the elapsed times come from the local measurement report. [SQL queries and individual runs](docs/feed-performance.md)

### Cursor-based feed pagination

The API previously returned the full feed, which React sorted on the client. It now fetches one page at a time using a `(CreatedAt, Id)` cursor and a composite SQLite index. `Id` breaks ties when posts share the same timestamp. Both React and Angular load more pages as the user scrolls and let the user retry a failed load. [Pagination and infinite scrolling (`8ba6572`)](https://github.com/Brewixel/ReArt/commit/8ba657201f700f889f9fda8e9b3dabd92cf095e4)

### Idempotent likes

A unique index on `(PostId, UserId)` enforces one like per user per post. Before adding the constraint, the migration keeps the earliest like for each pair and removes rows with no user. Repeated adds use `ON CONFLICT DO NOTHING`. Repeated removals delete by the same pair, so a retry leaves the post unliked. SQLite tests cover concurrent add and remove requests and migration of legacy data. [Idempotent likes (`63fdb4e`)](https://github.com/Brewixel/ReArt/commit/63fdb4e5852f50681017cbd87e817f9d28669470)

## Tech stack

| Component | Stack | What it does |
| --- | --- | --- |
| [API](API/) | ASP.NET Core 8, EF Core, SQLite, MediatR, SignalR | Provides JWT authentication, posts, user profiles, likes, and real-time comments |
| [React client](clients/react/) | React, TypeScript, MobX, Vite | The main client. Supports sign-up, sign-in, browsing the feed, publishing and editing posts, viewing profiles, liking posts, and commenting |
| [Angular client](clients/angular/) | Angular, TypeScript, RxJS | Supports sign-up, sign-in, browsing the feed, and viewing individual posts |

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
