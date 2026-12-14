# ReArt — Full-Stack Web Application for Digital Artists

## Table of contents

- [Deployment and usage](#deployment-and-usage)
  - [Start the API](#start-the-api)
  - [Start the React client](#start-the-react-client)
  - [Start the Angular client](#start-the-angular-client)
  - [Try the demo](#try-the-demo)
- [Tech stack](#tech-stack)
- [Project overview](#project-overview)
- [Engineering highlights](#engineering-highlights)
- [Architecture](#architecture)
- [Frontend development](#frontend-development)
  - [React client](#react-client)
  - [Angular client](#angular-client)
- [Backend improvements](#backend-improvements)
  - [Feed query optimization](#feed-query-optimization)
  - [Cursor-based feed pagination](#cursor-based-feed-pagination)
  - [Idempotent likes](#idempotent-likes)
- [Testing](#testing)

## Deployment and usage

To run ReArt locally, install the .NET 8 SDK and Node.js 22 with npm. Start the API first, then either or both web clients in separate terminals.

### Start the API

From the repository root:

~~~sh
cd API
dotnet run --launch-profile http
~~~

In `Development`, the API applies EF Core migrations at startup and seeds demo data if the users and posts tables are both empty. No separate database server is required.

The API listens at http://localhost:5010. Open [Swagger UI](http://localhost:5010/swagger) to explore and test the HTTP endpoints.

### Start the React client

From the repository root in a separate terminal:

~~~sh
cd clients/react
npm ci
npm run dev
~~~

Open [http://localhost:3000](http://localhost:3000). This is the primary client and offers the most complete user experience.

### Start the Angular client

From the repository root in a separate terminal:

~~~sh
cd clients/angular
npm ci
npm start
~~~

Open [http://localhost:4200](http://localhost:4200). Both clients can run at the same time and use the same API.

### Try the demo

On a fresh local database, the API creates 100 demo accounts. Each account has 5–100 posts that share a pool of 47 images. Each post has 2–100 likes from distinct demo accounts.

Sign in as `reart.demo.alex@example.test`, `reart.demo.mira@example.test`, or `reart.demo.sam@example.test`. All demo accounts use the password `ReArtDemo2026!`, including numbered accounts from `reart.demo.004@example.test` through `reart.demo.100@example.test`. You can also register a new account.

With the React client:

1. Browse the feed, scroll to load more posts, and like a post.
2. Publish your own post with an image and edit it.
3. Open the same post in two browser tabs and submit a comment in one. The comment appears in the other tab without a page refresh.

To inspect cursor pagination, open your browser's Network tab and look for follow-up `GET /api/posts` requests with a `cursor` parameter as you scroll.

**Optional:** To apply migrations manually rather than at startup, install the [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet) 8.x (`dotnet tool install --global dotnet-ef --version 8.0.8`), then run `dotnet ef database update --project ../Persistance --startup-project .` from the `API` directory.

## Tech stack

| Area | Technologies |
|---|---|
| Backend | .NET 8, ASP.NET Core Web API |
| Application logic | MediatR, FluentValidation, AutoMapper |
| Persistence | Entity Framework Core 8, SQLite |
| Authentication | ASP.NET Core Identity, JWT |
| Real-time communication | ASP.NET Core SignalR |
| React client | React 18, TypeScript, MobX, Vite, React Router, Axios, Formik, Yup |
| Angular client | Angular 19, TypeScript, RxJS, Reactive Forms |
| Backend testing | xUnit, Moq, SQLite |

## Project overview

ReArt is a web application for digital artists to publish, discover, and share their work.

I developed ReArt independently as a full-stack project, implementing features end to end — from database design and business logic to API contracts, client-side state management, and user interfaces.

The application includes user registration and authentication, image-based posts, user profiles, likes, and real-time comments. It has two TypeScript clients built on the same ASP.NET Core backend: a primary React application and a smaller Angular client.

The project builds on [ArtBook](https://github.com/Brewixel/ArtBook), my original graduation project. I continue to evolve the codebase, revisiting earlier design decisions and improving query performance, data consistency, and the user experience.

## Engineering highlights

| Challenge | Solution |
|---|---|
| Expensive image-heavy feed queries | EF Core DTO projection instead of loading entire like collections — about 15× faster in a local comparison |
| Loading the entire feed at once | Server-side keyset pagination and infinite scrolling in both clients |
| Duplicate likes under concurrent requests | Database-level uniqueness and idempotent add/remove operations |
| Keeping feed and post details consistent | Shared React state with a post registry and updates from API responses |
| Real-time interaction between users | SignalR hub with post-specific groups and a reactive comments UI |
| Supporting multiple clients | Shared REST API used by React and Angular, with typed client-side API models |

## Architecture

ReArt is organized as a monorepo containing one backend and two independent web clients.

- [API](API/) — HTTP controllers, JWT authentication, Swagger, and a SignalR hub.
- [Application](Application/) — feature-oriented MediatR commands and queries, DTOs, and validation.
- [Domain](Domain/) — users, posts, images, likes, and comments.
- [Persistance](Persistance/) — EF Core data context, migrations, and database configuration.
- [Infrastructure](Infrastructure/) — implementations of infrastructure abstractions, including current-user access.
- [React client](clients/react/) — the primary application.
- [Angular client](clients/angular/) — an alternative implementation of authentication and feed browsing.

Both clients communicate with the same REST API. The React client also connects to the SignalR hub for live comments. HTTP controllers and the hub delegate application operations to MediatR handlers.

## Frontend development

The frontend is part of the same end-to-end development process: API contracts, authentication, data fetching, state management, forms, and real-time updates are integrated into working user workflows.

### React client

- **Application state:** MobX stores organize post, user, comment, and application state; a shared post registry keeps feed and detail views consistent when a post is edited or liked.
- **Server-driven feed:** infinite scrolling with `IntersectionObserver`, cursor-based API requests, duplicate prevention, loading indicators, and retry actions.
- **User workflows:** registration, sign-in, profiles, image upload and preview, post creation, editing and deletion, and likes.
- **Forms and API integration:** Formik and Yup validation, reusable form components, typed Axios requests, JWT attachment, and centralized HTTP error handling.
- **Real-time comments:** the SignalR client loads existing comments and listens for new ones, updating the UI through MobX without requiring a page refresh.

[React source code](clients/react/src/)

### Angular client

The Angular client implements registration, sign-in, feed browsing with infinite scrolling, and individual post pages against the same REST API.

- Standalone components and feature-based routing, with lazy-loaded authentication routes.
- RxJS services and observable state for posts, loading, and pagination.
- Reactive Forms, an authentication guard, and an HTTP interceptor for JWT authentication.
- Cursor-based pagination with loading and retry states, using the same backend contract as React.

The Angular implementation has a narrower feature scope than React and demonstrates an alternative approach to client-side architecture and state management.

[Angular source code](clients/angular/src/app/)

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

## Testing

Run the backend tests from the repository root:

~~~sh
dotnet test ReArt.sln
~~~

The [test suite](tests/API.Tests/) uses xUnit, Moq, and SQLite to cover:

- Controller response mapping and parameter forwarding.
- Cursor pagination with tied timestamps, last-page detection, and invalid parameters.
- Feed and post detail DTO projections, including like counts and the current user's like status.
- Concurrent like creation and removal, and migration of legacy duplicate likes.

The demo above provides a manual end-to-end workflow for exercising the application through the browser.
