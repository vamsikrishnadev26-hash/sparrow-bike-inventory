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

On first start the database (`data/inventory.db`) is created and filled with 21 sample items, several of them already low on stock.

**Demo accounts:**

| Username | Password | Can do |
|---|---|---|
| `owner` | `owner123` | Everything, including the **Staff** page (add people, deactivate, reset passwords) |
| `staff` | `bike123` | Inventory only |

| Command | What it does |
|---|---|
| `npm start` | Build the UI and serve everything at http://localhost:3000 |
| `npm run dev` | Development mode: API with `dotnet watch` on :3000 and Vite hot reload on http://localhost:5173 |
| `npm test` (or `dotnet test`) | Run the test suite |

To start over with fresh sample data, stop the app and delete `data/inventory.db`.

You can also open `Sparrow.sln` in Visual Studio or Rider. Run `npm run build --prefix web` once first if you want the API to serve the UI.

### Try this
1. Sign in as `owner` / `owner123`.
2. Click **Sell** on *Inner tube 700x25c* and sell 3. The stock count and history update.
3. Try to sell more than is in stock. You'll get an error, and nothing changes.
4. Tick **Low stock only**, or open the **Reorder list** tab.
5. Open an item → **Stock count** → enter what's "on the shelf" with a reason.
6. **+ New item**, then try a duplicate SKU such as `TUB-700-25`.
7. Open the **Staff** tab, add a person, sign in as them in another browser, then **Deactivate** them. Their next click sends them back to the sign-in page.

---

## Project layout

```
api/
  Program.cs                  startup: DI, database creation and seeding, error handling, static files
  Domain/Item.cs              Item and StockMovement entities, categories, movement types
  Data/AppDbContext.cs        EF Core model (unique SKU, check constraints)
  Data/SeedData.cs            sample bike shop stock + default staff account
  Services/InventoryService.cs  all business rules
  Contracts/                  request/response DTOs and validation
  Endpoints/InventoryEndpoints.cs  HTTP routes (all require sign-in)
  Endpoints/AuthEndpoints.cs  login, logout, current user
  Endpoints/UserEndpoints.cs  staff accounts (owner only)
api.tests/
  InventoryServiceTests.cs    business rules against in-memory SQLite
  ApiTests.cs                 full HTTP tests with WebApplicationFactory
  AuthTests.cs                sign-in, sign-out, locked routes
  UserTests.cs                owner-only staff management, deactivation, password reset
web/                          React app (src/components, src/api.ts, src/types.ts)
```

---

## Decision record

### Assumptions
- **The shop:** one location, a few staff, and an owner who also works the counter. Stock is a few hundred SKUs of parts (tubes, tires, pads, chains), accessories and tools, plus a handful of bikes on the floor.
- **Today they track stock in their heads or on a spreadsheet.** They find out they're out of something when a customer asks for it or a mechanic needs it mid-repair.
- **Users:** counter staff and mechanics (record sales and parts used, check if something's in stock) and the owner (decide what to reorder).
- **"App" means a web app.** It runs in the browser on the counter computer, a tablet or a phone, so there's nothing to install from an app store.
- **Device:** a shared computer or tablet at the counter, so controls are large and the layout works on narrower screens.
- **Sales and payments already happen in a POS or a cash register.** This app tracks quantities, not money.
- **Everyone signs in as themselves.** A shared password can't be taken back when someone leaves, so each person gets their own account. The owner manages accounts; staff only manage stock.

### Problem selection
"We need an app for our shop" could mean a website, online store, repair booking, POS or inventory. I picked **stock tracking**, because running out of common parts costs a small shop money directly: a lost sale at the counter, or a repair that waits days for a $25 set of brake pads. It's also a problem every shop has, whatever else it sells, and it gives the owner something a cash register doesn't: **what to reorder, and how much.**

I chose not to build an online store or booking system first. Those solve problems the shop may not have, and existing tools already do them well.

### Scope
**Built**
- Personal sign-in for each person, with two roles: **Owner** and **Staff**
- A **Staff** page (owner only): add people, deactivate people who leave (they're signed out immediately), reactivate, reset passwords
- Each stock change records **who** made it
- An inventory list with search (name or SKU), category filter and a low-stock filter
- Add and edit items (SKU, name, category, bin location, price, reorder level, opening stock)
- Stock movements: **Receive** (delivery), **Sell / use** (counter sale or repair) and **Stock count** (set the quantity to what's physically there, with a required reason)
- A history of every stock change per item
- A **reorder list**, most urgent first, with a suggested order quantity
- Validation on both client and server; stock can never go negative

**Deliberately not built**
| Left out | Why |
|---|---|
| Self-service password change, password rules, account lockout | The owner can reset passwords. More account features aren't needed for a 3–5 person shop yet. |
| Suppliers and purchase orders | The reorder list covers "what to order". Tracking orders to suppliers comes next. |
| POS, payments, invoicing | The shop already has a till. Duplicating it adds risk, not value. |
| Barcode scanning | Useful, but it needs hardware decisions. Search by SKU works for now. |
| Multiple locations | One shop. Could add a `LocationId` later. |
| Deleting items | Deleting would break the history. Archiving would be the next step instead. |
| Cost price and margins | Kept the model small. Price is retail only. |

### Technical choices
- **ASP.NET Core Minimal API:** a small, fast API with very little ceremony. Seven endpoints don't need controllers. It's also the stack I'm most comfortable with.
- **EF Core + SQLite:** a real relational database stored in one file, with zero setup for whoever runs this. The right size for one shop. Moving to SQL Server or Postgres is a provider change (`UseSqlServer`) plus migrations.
- **Business rules in one service (`InventoryService`).** Endpoints only validate input and map results to HTTP. Exceptions (`NotFoundException`, `ConflictException`) become 404 and 409 in one middleware, so every error has the same JSON shape.
- **Stock changes are recorded as movements, not edits.** Quantity is only changed by `RecordMovementAsync`, which updates the item and writes the history row in one transaction. That gives an audit trail and stops anyone typing over the number. `PUT /items/{id}` deliberately ignores quantity.
- **Defence in depth:** validation in the UI for fast feedback, validation in the API as the real gate, and database constraints (unique SKU with case-insensitive collation, `CHECK (Quantity >= 0)`) as the last line.
- **Cookie sign-in with ASP.NET Core's built-in authentication.** No extra packages. The cookie is HttpOnly (JavaScript can't read it), and passwords are hashed with ASP.NET Core Identity's `PasswordHasher`. API calls without a valid cookie get a JSON 401 instead of a redirect, so the React app can show the login page.
- **Locking out someone who leaves.** A cookie normally stays valid until it expires. To end it early, each user has a `SessionVersion` that's stored in their cookie. Deactivating someone or resetting their password bumps the number, and a check on every request (`OnValidatePrincipal` in `Program.cs`) rejects any cookie with an old number. **Roles** are a claim in the cookie; the `OwnerOnly` policy protects `/api/users`.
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
| POST | `/api/auth/login` | `{ username, password }` → sets the sign-in cookie |
| POST | `/api/auth/logout` | Clears the cookie |
| GET | `/api/auth/me` | The signed-in user (401 if not signed in) |

| GET | `/api/users` | List accounts (owner only) |
| POST | `/api/users` | `{ username, password, role }` add a person (owner only) |
| POST | `/api/users/{id}/deactivate` | Lock someone out, including their open sessions (owner only) |
| POST | `/api/users/{id}/activate` | Let them sign in again (owner only) |
| POST | `/api/users/{id}/password` | `{ password }` reset a password (owner only) |

All inventory routes require sign-in (401 without it); `/api/users` also requires the Owner role (403 for staff).

Errors are always `{ "error": { "message", "fields"? } }`. Status codes: 400 for validation (with per-field messages) or malformed JSON, 404, and 409 for a duplicate SKU or not enough stock.

**Rules worth knowing**
- *Low stock* means `Quantity <= ReorderLevel` and `ReorderLevel > 0`. A reorder level of 0 means "don't restock automatically", for one-off items such as bikes.
- *Suggested order* is `ReorderLevel × 2 − Quantity`, a simple rule that brings stock back up to twice the reorder level.

### Testing approach
Tests cover the places where a bug would cost the shop money or trust:
- **`InventoryServiceTests`:** the business rules against a real in-memory SQLite database (not a mock, so constraints and queries are exercised too). They cover receive/sell/adjust maths, stock never going negative (and nothing being saved when a sale is rejected), opening stock creating history, duplicate SKUs ignoring case, and low-stock and reorder logic.
- **`ApiTests`:** the whole app over HTTP with `WebApplicationFactory`, using a temporary database. They cover validation errors with field names, 404 and 409, malformed JSON returning 400 (not 500), and `PUT` not being able to change quantity.
- **`AuthTests`:** inventory routes return 401 when not signed in, wrong password returns 401, and signing in then out gives and removes access.
- **`UserTests`:** staff get 403 on account management; the owner can add people; a deactivated person's open session stops working at once and they can't sign in; the owner can't deactivate themselves; a password reset invalidates the old password and old sessions.

I didn't add frontend unit tests. The UI is thin over the API, so with limited time I tested the main flows by hand in the browser (see "Try this"). Component tests for the forms would be next.

### Trade-offs and known limitations
- **`EnsureCreated` instead of EF migrations:** simpler for a demo that starts from an empty file. Before real use I'd switch to migrations so the schema can evolve without losing data.
- The demo accounts have simple passwords. Change them on the Staff page before real use.
- Checking the account on every request is one extra small database query per call. That's fine for a shop; a bigger system would cache it.
- No self-service "forgot password". The owner resets it.
- Two people on the same item at once: each movement is applied in a transaction, so counts stay correct, but the other person's screen only refreshes after their next action.
- Search uses SQL `LIKE`, which is fine for hundreds of items but not for tens of thousands.
- Prices are retail only, so the reorder list can't estimate supplier cost.

### Next steps
1. **Suppliers and purchase orders:** turn the reorder list into a PO, then "receive PO" updates stock in one step.
2. **Barcode scanning** for receive and sell (most USB scanners just type the SKU).
3. **Staff can change their own password**, and the owner sees a log of sign-ins.
4. **EF migrations** and SQL Server for a longer-lived deployment.
5. **Reports:** best sellers, slow movers and stock value.
6. CSV import/export, so the shop can load its existing spreadsheet.

### Time spent
About 3 hours in total: ~2 hours scoping and building with an AI coding assistant (including adding sign-in and staff accounts), and ~1 hours reviewing, running and testing the code myself and getting it ready to submit.

### Use of AI tools
I used Claude, while building this project. It helped me to gather information and inventory list for the project, creating tests and this README, based on my decisions about what to build and how it should work: for example replacing a shared login with personal accounts after I realised a shared password couldn't lock out someone who leaves. I reviewed and ran everything myself, tested it on my machine, and made changes where needed.
