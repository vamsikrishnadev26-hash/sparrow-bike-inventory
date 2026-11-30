# Sparrow Cycles – Shop Inventory

A small inventory app for an independent bike shop. Staff can see what's in stock, record deliveries, sales and shelf counts, and get a reorder list of what's running low.

- **Backend:** ASP.NET Core 10 Minimal API (C#), Entity Framework Core
- **Database:** SQLite (a single file, nothing to install)
- **Frontend:** React + TypeScript (Vite)
- **Tests:** xUnit, including integration tests with `WebApplicationFactory`

---

## Run it

**Requirements**
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org) LTS (only used to build the React app)

```bash
npm install     # installs the frontend packages
npm start       # builds the UI, then runs the API, which serves everything at http://localhost:3000
```

On first start the database (`data/inventory.db`) is created and filled with 21 sample items, several of them already low on stock. There are no accounts or passwords.

| Command | What it does |
|---|---|
| `npm start` | Build the UI and serve everything at http://localhost:3000 |
| `npm run dev` | Development mode: API with `dotnet watch` on :3000 and Vite hot reload on http://localhost:5173 |
| `npm test` (or `dotnet test`) | Run the test suite |

To start over with fresh sample data, stop the app and delete `data/inventory.db`.

You can also open `Sparrow.sln` in Visual Studio or Rider. Run `npm run build --prefix web` once first if you want the API to serve the UI.

### Try this
1. Click **Sell** on *Inner tube 700x25c* and sell 3. The stock count and history update.
2. Try to sell more than is in stock. You'll get an error, and nothing changes.
3. Tick **Low stock only**, or open the **Reorder list** tab.
4. Open an item → **Stock count** → enter what's "on the shelf" with a reason.
5. **+ New item**, then try a duplicate SKU such as `TUB-700-25`.

---

## Project layout

```
api/
  Program.cs                  startup: DI, database creation and seeding, error handling, static files
  Domain/Item.cs              Item and StockMovement entities, categories, movement types
  Data/AppDbContext.cs        EF Core model (unique SKU, check constraints)
  Data/SeedData.cs            sample bike shop stock
  Services/InventoryService.cs  all business rules
  Contracts/                  request/response DTOs and validation
  Endpoints/InventoryEndpoints.cs  HTTP routes
api.tests/
  InventoryServiceTests.cs    business rules against in-memory SQLite
  ApiTests.cs                 full HTTP tests with WebApplicationFactory
web/                          React app (src/components, src/api.ts, src/types.ts)
```

---

## Decision record

### Assumptions
- **The shop:** one location, a few staff, and an owner who also works the counter. Stock is a few hundred SKUs of parts (tubes, tires, pads, chains), accessories and tools, plus a handful of bikes on the floor.
- **Today they track stock in their heads or on a spreadsheet.** They find out they're out of something when a customer asks for it or a mechanic needs it mid-repair.
- **Users:** counter staff and mechanics (record sales and parts used, check if something's in stock) and the owner (decide what to reorder).
- **Device:** a shared computer or tablet at the counter, so controls are large and the layout works on narrower screens.
- **Sales and payments already happen in a POS or a cash register.** This app tracks quantities, not money.
- **The shop is trusted and internal.** There's no login, because everyone at the counter does the same job.

### Problem selection
"We need an app for our shop" could mean a website, online store, repair booking, POS or inventory. I picked **stock tracking**, because running out of common parts costs a small shop money directly: a lost sale at the counter, or a repair that waits days for a $25 set of brake pads. It's also a problem every shop has, whatever else it sells, and it gives the owner something a cash register doesn't: **what to reorder, and how much.**

I chose not to build an online store or booking system first. Those solve problems the shop may not have, and existing tools already do them well.

### Scope
**Built**
- An inventory list with search (name or SKU), category filter and a low-stock filter
- Add and edit items (SKU, name, category, bin location, price, reorder level, opening stock)
- Stock movements: **Receive** (delivery), **Sell / use** (counter sale or repair) and **Stock count** (set the quantity to what's physically there, with a required reason)
- A history of every stock change per item
- A **reorder list**, most urgent first, with a suggested order quantity
- Validation on both client and server; stock can never go negative

**Deliberately not built**
| Left out | Why |
|---|---|
| Login and roles | A small team with one shared counter device. Adds setup with little value right now. |
| Suppliers and purchase orders | The reorder list covers "what to order". Tracking orders to suppliers comes next. |
| POS, payments, invoicing | The shop already has a till. Duplicating it adds risk, not value. |
| Barcode scanning | Useful, but it needs hardware decisions. Search by SKU works for now. |
| Multiple locations | One shop. Could add a `LocationId` later. |
| Deleting items | Deleting would break the history. Archiving would be the next step instead. |
| Cost price and margins | Kept the model small. Price is retail only. |

### Technical choices
- **ASP.NET Core Minimal API:** a small, fast API with very little ceremony. Seven endpoints don't need controllers. It's also the stack I know best, so I can explain and extend every line.
- **EF Core + SQLite:** a real relational database stored in one file, with zero setup for whoever runs this. The right size for one shop. Moving to SQL Server or Postgres is a provider change (`UseSqlServer`) plus migrations.
- **Business rules in one service (`InventoryService`).** Endpoints only validate input and map results to HTTP. Exceptions (`NotFoundException`, `ConflictException`) become 404 and 409 in one middleware, so every error has the same JSON shape.
- **Stock changes are recorded as movements, not edits.** Quantity is only changed by `RecordMovementAsync`, which updates the item and writes the history row in one transaction. That gives an audit trail and stops anyone typing over the number. `PUT /items/{id}` deliberately ignores quantity.
- **Defence in depth:** validation in the UI for fast feedback, validation in the API as the real gate, and database constraints (unique SKU with case-insensitive collation, `CHECK (Quantity >= 0)`) as the last line.
- **Money is stored as integer cents** to avoid rounding errors.
- **React + TypeScript (Vite):** quick to build, with typed API responses (`web/src/types.ts`).
- **In production, one process serves the API and the built UI,** so there's no CORS and a single command starts everything.

```
web/ (React)  ──fetch /api──►  Endpoints (validation, HTTP mapping)
                                    │
                                    ▼
                          InventoryService (business rules, transactions)
                                    │
                                    ▼
                          EF Core → SQLite: Items, StockMovements
```

**API**
| Method | Route | Purpose |
|---|---|---|
| GET | `/api/items?search=&category=&lowStock=true` | List and filter items |
| POST | `/api/items` | Create an item (with optional opening stock) |
| GET | `/api/items/{id}` | Item with its last 50 stock movements |
| PUT | `/api/items/{id}` | Edit details (not quantity) |
| POST | `/api/items/{id}/movements` | `{ type: RECEIVE \| SELL \| ADJUST, quantity, note }` |
| GET | `/api/reorder` | Items at or below reorder level, with suggested order |

Errors are always `{ "error": { "message", "fields"? } }`. Status codes: 400 for validation (with per-field messages) or malformed JSON, 404, and 409 for a duplicate SKU or not enough stock.

**Rules worth knowing**
- *Low stock* means `Quantity <= ReorderLevel` and `ReorderLevel > 0`. A reorder level of 0 means "don't restock automatically", for one-off items such as bikes.
- *Suggested order* is `ReorderLevel × 2 − Quantity`, a simple rule that brings stock back up to twice the reorder level.

### Testing approach
Tests cover the places where a bug would cost the shop money or trust:
- **`InventoryServiceTests`:** the business rules against a real in-memory SQLite database (not a mock, so constraints and queries are exercised too). They cover receive/sell/adjust maths, stock never going negative (and nothing being saved when a sale is rejected), opening stock creating history, duplicate SKUs ignoring case, and low-stock and reorder logic.
- **`ApiTests`:** the whole app over HTTP with `WebApplicationFactory`, using a temporary database. They cover validation errors with field names, 404 and 409, malformed JSON returning 400 (not 500), and `PUT` not being able to change quantity.

I didn't add frontend unit tests. The UI is thin over the API, so with limited time I tested the main flows by hand in the browser (see "Try this"). Component tests for the forms would be next.

### Trade-offs and known limitations
- **`EnsureCreated` instead of EF migrations:** simpler for a demo that starts from an empty file. Before real use I'd switch to migrations so the schema can evolve without losing data.
- No authentication. Anyone who can reach the app can change stock.
- Two people on the same item at once: each movement is applied in a transaction, so counts stay correct, but the other person's screen only refreshes after their next action.
- Search uses SQL `LIKE`, which is fine for hundreds of items but not for tens of thousands.
- Prices are retail only, so the reorder list can't estimate supplier cost.

### Next steps
1. **Suppliers and purchase orders:** turn the reorder list into a PO, then "receive PO" updates stock in one step.
2. **Barcode scanning** for receive and sell (most USB scanners just type the SKU).
3. **Staff logins** (ASP.NET Core Identity), so history shows *who* made each change.
4. **EF migrations** and SQL Server for a longer-lived deployment.
5. **Reports:** best sellers, slow movers and stock value.
6. CSV import/export, so the shop can load its existing spreadsheet.

### Time spent
About 3 hours in total: ~1.5 hours scoping and building with an AI assistant, and ~1.5 hours reviewing, running and testing the code myself and getting it ready to submit.

### Use of AI tools
I used Claude (an AI assistant) to help me write the code, tests and this README, based on my decisions about what to build. I went through all of it myself, ran the app and the tests, and made changes where needed.
