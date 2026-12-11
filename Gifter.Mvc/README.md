# Gifter MVC — Multi-marketplace search

ASP.NET Core MVC / .NET 10 / EF Core SQLite. Gemini generates gift ideas. Tiki (public webpage data), Lazada and TikTok Shop (SearchAPI) supply real listings. One best matching listing per enabled marketplace is retained for each idea. Listings are not necessarily identical variants. No Shopee live search.

## Run on your Mac

1. Install .NET 10 SDK and use a compatible `dotnet-ef` 10.x tool. In the folder with `Gifter.Mvc.csproj`:

```bash
dotnet --version
dotnet user-secrets set 'SearchApi:ApiKey' 'YOUR_NEW_SEARCHAPI_KEY'
dotnet user-secrets set 'Gemini:ApiKey' 'YOUR_NEW_GEMINI_KEY'
dotnet restore Gifter.Mvc.csproj
dotnet build Gifter.Mvc.csproj
dotnet ef database update --context SqliteGifterContext -- --environment Development
dotnet run --project Gifter.Mvc.csproj
```

If `dotnet ef` is not installed: `dotnet tool install --global dotnet-ef --version '10.*'`. If already installed, verify `dotnet ef --version`. User Secrets are read in Development (the supplied launch profile uses Development); do not commit keys. The uploaded source contained keys; rotate them in both providers' dashboards. The supplied archive intentionally excludes `App_Data`, `bin`, `obj` and real keys. Stop the old app and copy its entire `App_Data/` directory into the new project if retaining local conversations, SQLite and cookie protection keys; back it up first. Otherwise use `database update` to create a fresh database. Existing migrations are unchanged: offers are serialized into the existing `GiftReply.DetailsJson` column. New offers property is optional for older saved responses.

## Diagnosis

Use a new conversation (Bắt đầu lại), then prompt: `Tìm quà sinh nhật cho bạn thân, thích uống nước và đi làm, ngân sách 100k–500k.` Inspect console logs, not just the cards. Logs never include API keys or full response bodies. For each engine `sending request`, `HTTP`, `raw` followed by `mapped`, `valid`, `budget`, `matched` expose the stages where results disappear. `cache hit` means cached mapped results; restart or set CacheMinutes to 0 for a fresh check. 401/403: verify key/access; 429: check quota/rate; timeout: upstream/queue/network; raw > 0 but mapped = 0: inspect schema, currency, URLs; mapped > 0 but matched = 0: inspect keyword match or budget. A platform with no valid listings is not displayed as a real offer. With no offers, Tiki search is a clearly labeled fallback link, not a verified product.

`SearchApi:TimeoutSeconds` is clamped 2–60s, Tiki 7s, Gemini 2–50s; the browser receives the sum of Gemini, the maximum provider timeout and a 15s margin. With shipped defaults it is 93s. `ProductSearch:MinKeywordMatch` defaults to 0.6; minimum 1 matched term. Budget is not relaxed. One request may fan out to 10 paid SearchAPI calls (up to 5 ideas × 2 engines); check quota before repeated tests. `SearchApi:CacheMinutes` applies to successful mapped results (including Tiki); no second raw response cache.

## Architecture

- `Models/ProductOffer.cs`: normalized provider data; `Models/Product.cs` (`ProductCard`): existing response/storage DTO with optional `Offers`.
- `ViewModels/HomeViewModel.cs`: asset state and browser timeout; guide options; `ProductOfferViewModel.cs`: public presentation fields only.
- `ViewComponents/GiftGuideViewComponent.cs`: prepares Guide select options and renders `Views/Shared/Components/GiftGuide/Default.cshtml`.
- `Views/Home/Index.cshtml`: composes `_GiftFinder`, `_GiftResults`, `_HowItWorks`, `_ProductCardTemplate`. The last contains inert HTML templates, cloned after asynchronous JSON arrives; no extra fetch per card.
- `wwwroot/js/product-card.js`: binds card/offer data using textContent, handles legacy product cards; `app.js` keeps interaction/state, sorting, feedback and rendering orchestration.
- `Services/ProductSearch`: provider-specific mapping, shared SearchAPI client, ranking/selection and diagnostic logs.

## Tests

```bash
dotnet run --project tests/SearchChecks/SearchChecks.csproj
```

The console harness uses fake HTTP results (no live calls) to exercise provider mapping, three marketplaces, strict budget, disabling providers, missing key fallback and old JSON deserialization. It still needs execution on a .NET 10 machine. Live validation additionally requires a valid key and remaining SearchAPI credits.

Authentication popups remain UI demos; no real account management was implemented in the original project or this refactor. SQLite history remains per browser identity. No SQL Server implementation or legacy import is present in this snapshot.
