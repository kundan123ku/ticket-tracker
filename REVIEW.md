# Part 2: Code review

I reviewed both samples the way I would in a pull request: the problems are ranked by severity, each one says why it matters, and the fix is shown at the end of each section.

- [Sample 1: C# `OrdersController`](#sample-1-c-orderscontroller)
- [Sample 2: SQL report query](#sample-2-sql-server-report-query)
- [Bonus: LLM suggestions for new tickets](#bonus-llm-priority-and-summary-for-new-tickets)

---

## Sample 1: C# `OrdersController`

**Overall:** I would not merge this. It has an SQL injection, a production `sa` password in the source, and a `Create` method that tells the client "OK" even when saving failed. The rest is mostly resource leaks and slow code.

### Problems, most severe first

**Critical**

| # | Problem | Why it matters |
| --- | --- | --- |
| 1 | **SQL injection.** `customer` is pasted into the SQL text: `"... CustomerName = '" + customer + "'"`. | Anyone can send `' OR 1=1 --` to read every order, or `'; DROP TABLE Orders; --` to destroy data. This is the most dangerous line in the file. |
| 2 | **Hard-coded production credentials.** Server name, the `sa` user and its password are in the source code. | Everyone with repo access (and every copy of the repo) has full control of the production database. The password must be treated as leaked and rotated. `sa` should never be used by an application. |
| 3 | **`catch (Exception) { return Ok(); }`** in `Create`. | If saving fails for any reason (database down, constraint error, bug), the client is told it worked. Orders are lost without anyone noticing, and nothing is logged, so the cause can never be found. |
| 4 | **No authentication or authorization.** There is no `[Authorize]`. | Anyone on the internet can read any customer's orders (personal data) and create orders. |

**High**

| # | Problem | Why it matters |
| --- | --- | --- |
| 5 | **Over-posting.** `Create(Order order)` binds the database entity straight from the request, with no validation. | The caller can set any property (`Id`, `Total`, `Tax`, ...) and send nonsense such as a negative total or an empty customer. |
| 6 | **Unbounded result and `SELECT *`.** There is no paging and every column is read. | A customer with many orders returns a huge response and loads columns that are never used. This is a slow endpoint and an easy way to take the server down. |
| 7 | **Blocking on async code: `.GetStringAsync(...).Result`**, inside a loop. | Each call blocks a thread-pool thread while it waits. Under load the pool is exhausted and the whole API stalls; in some environments it can deadlock. |
| 8 | **One HTTP call per order, one after another (N+1).** | 200 orders means 200 sequential round trips. Latency grows with the number of orders, and the tax service is hit hard. |
| 9 | **`new HttpClient()` for every call.** | Each instance opens its own sockets, which are not released immediately, so the server can run out of ports. It also ignores DNS changes. Use `IHttpClientFactory`. |
| 10 | **`SqlConnection`, `SqlCommand` and `SqlDataReader` are never disposed or closed.** | Connections are never returned to the pool. After enough requests the pool is empty and every request fails with a timeout. |
| 11 | **`new ShopDbContext()` as a field.** | It is never disposed, it hides where the connection string comes from, and it cannot be replaced in tests. The context should be injected (dependency injection owns its lifetime). |
| 12 | **No handling for the tax call and the parsing.** `decimal.Parse(rate)` uses the server's culture and throws on anything unexpected. | A slow or failing tax service, or a body like `"n/a"`, turns the whole search into a 500. On a server with a comma-decimal culture, `"0.08"` is read wrongly. There is no timeout, retry or fallback. |

**Medium**

| # | Problem | Why it matters |
| --- | --- | --- |
| 13 | **Two data-access styles in one class** (raw ADO.NET in `Search`, EF Core in `Create`), and all the logic lives in the controller. | Harder to read and test; fixes have to be made twice. Controllers should translate HTTP; a service or `DbContext` should do the work. |
| 14 | **The database entity `Order` is returned directly from the API.** | The public contract is tied to the table design, and internal fields leak. Use a response DTO. |
| 15 | **Synchronous database calls** (`ExecuteReader`, `SaveChanges`). | They block threads for the whole query. Use the async versions. |
| 16 | **`Create` returns a bare `200 OK`.** | A create should return `201 Created` with a `Location` header and the created order, so the client learns the new id. |
| 17 | **`customer` is not validated.** | `null` or very long values go straight into the query. Customer names also end up in URLs and therefore in access logs, which is personal data. |
| 18 | **No logging and no `CancellationToken`.** | Failures leave no trace, and work continues after the client has gone away. |

**Low**

| # | Problem | Why it matters |
| --- | --- | --- |
| 19 | **Manual mapping by column name with casts**: `(int)reader["Id"]`. | Breaks with `DBNull` or a changed column type, and silently ignores new columns. Let EF Core map, or project with `Select`. |
| 20 | **`CustomerName = ...` probably has no index.** | A full table scan per search on a big table. Add an index on `CustomerName` and check the plan. |
| 21 | **Tax is recalculated through a remote call on every search.** | It is a design smell: the amount should be calculated once when the order is created and stored with it (it also makes old orders stable if rates change). |

### Rewritten version

What changed: injected `DbContext` and typed `HttpClient`, EF Core LINQ (so the value is always a parameter), DTOs with validation, `[Authorize]`, paging, async with cancellation, bounded parallel tax calls with a timeout and a safe fallback, `201 Created`, and no swallowed exceptions (they reach the global error handler, which logs them and returns a `500` ProblemDetails). Connection strings come from configuration.

```csharp
// Orders/Order.cs
using System.ComponentModel.DataAnnotations;

namespace Shop.Orders;

public class Order
{
    public int Id { get; set; }
    public string CustomerName { get; set; } = "";
    public decimal Total { get; set; }
}

// What the API accepts and returns, instead of the database entity.
public class CreateOrderRequest
{
    [Required, StringLength(200)]
    public string CustomerName { get; set; } = "";

    [Range(0.01, 1_000_000)]
    public decimal Total { get; set; }
}

// Tax is null when the tax service could not be reached.
public record OrderDto(int Id, string CustomerName, decimal Total, decimal? Tax);
```

```csharp
// Orders/OrdersController.cs
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Shop.Orders;

[ApiController]
[Authorize]
[Route("api/orders")]
public class OrdersController(ShopDbContext db, ITaxClient taxClient) : ControllerBase
{
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<OrderDto>>> Search(
        [Required, StringLength(200)] string customer,
        [Range(1, 200)] int pageSize = 50,
        CancellationToken ct = default)
    {
        // EF Core sends "customer" as a SQL parameter, so it cannot change the query.
        var orders = await db.Orders
            .AsNoTracking()
            .Where(o => o.CustomerName == customer)
            .OrderBy(o => o.Id)
            .Take(pageSize)
            .ToListAsync(ct);

        var taxes = await taxClient.GetTaxesAsync(orders.Select(o => o.Id), ct);

        return orders
            .Select(o => new OrderDto(o.Id, o.CustomerName, o.Total, taxes.GetValueOrDefault(o.Id)))
            .ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDto>> GetById(int id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, ct);
        return order is null ? NotFound() : new OrderDto(order.Id, order.CustomerName, order.Total, null);
    }

    [HttpPost]
    public async Task<ActionResult<OrderDto>> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var order = new Order { CustomerName = request.CustomerName, Total = request.Total };
        db.Orders.Add(order);

        // No try/catch: if saving fails, the exception reaches the global handler,
        // which logs it and returns a 500. The client is never told "OK" by mistake.
        await db.SaveChangesAsync(ct);

        var dto = new OrderDto(order.Id, order.CustomerName, order.Total, null);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, dto);
    }
}

public class ShopDbContext(DbContextOptions<ShopDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
}
```

```csharp
// Orders/TaxClient.cs
using System.Collections.Concurrent;
using System.Globalization;

namespace Shop.Orders;

public interface ITaxClient
{
    Task<IReadOnlyDictionary<int, decimal>> GetTaxesAsync(IEnumerable<int> orderIds, CancellationToken ct);
}

// A typed client: HttpClient comes from IHttpClientFactory, so sockets are reused.
public class TaxClient(HttpClient http, ILogger<TaxClient> logger) : ITaxClient
{
    public async Task<IReadOnlyDictionary<int, decimal>> GetTaxesAsync(
        IEnumerable<int> orderIds, CancellationToken ct)
    {
        var taxes = new ConcurrentDictionary<int, decimal>();

        // At most 5 calls at a time: faster than one by one, but kind to the tax service.
        var options = new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct };
        await Parallel.ForEachAsync(orderIds, options, async (id, token) =>
        {
            try
            {
                var text = await http.GetStringAsync($"tax/{id}", token);
                if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate))
                {
                    taxes[id] = rate;
                }
                else
                {
                    logger.LogWarning("Unexpected tax answer for order {OrderId}", id);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                // The tax service being down should not break the search: the tax stays empty.
                logger.LogWarning(ex, "Tax lookup failed for order {OrderId}", id);
            }
        });

        return taxes;
    }
}
```

```csharp
// Program.cs (the relevant lines)
builder.Services.AddDbContext<ShopDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Shop"))); // from user-secrets / env / Key Vault

builder.Services.AddHttpClient<ITaxClient, TaxClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["TaxApi:BaseUrl"]!);
    client.Timeout = TimeSpan.FromSeconds(3);
});

builder.Services.AddProblemDetails();
// ...
app.UseExceptionHandler(); // unexpected errors: logged, then a ProblemDetails 500
```

Not shown, but I would also do these: rotate the leaked `sa` password and give the app its own least-privilege SQL login; add an index on `Orders(CustomerName)`; store the tax when the order is created so `Search` needs no remote calls at all; and add a retry/circuit-breaker policy to the tax client (for example `AddStandardResilienceHandler`).

---

## Sample 2: SQL Server report query

```sql
SELECT *
FROM Orders o, Customers c
WHERE o.CustomerId = c.Id
  AND YEAR(o.OrderDate) = 2025
  AND c.Name LIKE '%' + @name + '%'
  AND o.Id NOT IN (SELECT OrderId FROM Refunds)
ORDER BY o.OrderDate DESC;
```

### Problems, most severe first

| # | Problem | Why it matters |
| --- | --- | --- |
| 1 | **`NOT IN (SELECT OrderId FROM Refunds)` and NULL.** If a single `Refunds.OrderId` is `NULL`, `NOT IN` is never true. | The query then returns **no rows at all**, silently. This is a correctness bug, not only a speed problem. `NOT EXISTS` does not have this trap, and it also lets SQL Server use a clean anti-join. |
| 2 | **`YEAR(o.OrderDate) = 2025`** applies a function to the column. | The predicate is not sargable: SQL Server cannot seek an index on `OrderDate` and has to scan all 20 million rows and compute `YEAR` for each. Use a date range: `>= '2025-01-01' AND < '2026-01-01'`. |
| 3 | **`LIKE '%' + @name + '%'`** starts with a wildcard. | No ordinary index can seek on it, so `Customers` is scanned. Also, a `%` or `_` typed by the user acts as a wildcard, and if `@name` is `varchar` while `Name` is `nvarchar` there is an implicit conversion on top. |
| 4 | **No limit or paging.** | A report that can return hundreds of thousands of rows has to sort all of them first (often spilling to tempdb) and send them all to the page. A page needs only 20 to 100 rows. |
| 5 | **`SELECT *` over two tables.** | It reads every column of both tables, so no narrow index can cover the query and every row needs a lookup into the table. `Id` also appears twice, which breaks clients that read columns by name. |
| 6 | **`ORDER BY o.OrderDate DESC` alone is not deterministic.** | Rows with the same date can appear in a different order on each run, so paging can repeat or skip rows. Add a tie-breaker (`o.Id`). |
| 7 | **Old comma join** (`FROM Orders o, Customers c WHERE ...`). | It works, but if the join condition is forgotten the result is a cross join of 20 million rows. Explicit `INNER JOIN` is clearer and safer. |
| 8 | **The year is hard-coded**, and **tables are not schema-qualified.** | The report cannot be reused for 2026, and `dbo.` avoids name-resolution surprises and plan-cache duplicates. |
| 9 | **Parameter sniffing risk.** | `@name` varies a lot in selectivity (`'a'` matches most customers, `'Zorn'` almost none), so one cached plan can be bad for the other. |

### Rewritten query

```sql
-- @name is the search text with \, %, _ and [ escaped by the caller.
DECLARE @name     nvarchar(100) = N'smith';
DECLARE @From     date = '2025-01-01';
DECLARE @To       date = '2026-01-01';          -- exclusive upper bound
DECLARE @Offset   int  = 0;
DECLARE @PageSize int  = 50;

SELECT o.Id,
       o.OrderDate,
       o.Total,
       c.Id   AS CustomerId,
       c.Name AS CustomerName
FROM dbo.Orders AS o
INNER JOIN dbo.Customers AS c ON c.Id = o.CustomerId
WHERE o.OrderDate >= @From
  AND o.OrderDate <  @To
  AND c.Name LIKE N'%' + @name + N'%' ESCAPE N'\'
  AND NOT EXISTS (SELECT 1 FROM dbo.Refunds AS r WHERE r.OrderId = o.Id)
ORDER BY o.OrderDate DESC, o.Id DESC
OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY
OPTION (RECOMPILE);   -- the plan depends a lot on @name, so do not reuse one plan for all values
```

For very deep pages, `OFFSET` gets slower the further it goes. A keyset version is better there: remember the last row's `(OrderDate, Id)` and add
`AND (o.OrderDate < @LastDate OR (o.OrderDate = @LastDate AND o.Id < @LastId))` instead of `OFFSET`.

### Indexes I would consider

```sql
-- Walk the 2025 range already in the right order, so TOP/FETCH can stop early,
-- and filter on CustomerId without going back to the table.
CREATE INDEX IX_Orders_OrderDate_Id
    ON dbo.Orders (OrderDate DESC, Id DESC)
    INCLUDE (CustomerId, Total);

-- Better when only a few customers match the search text: jump straight to their orders.
CREATE INDEX IX_Orders_CustomerId_OrderDate
    ON dbo.Orders (CustomerId, OrderDate DESC)
    INCLUDE (Total);

-- Lets NOT EXISTS find a refund for an order with a single seek.
CREATE INDEX IX_Refunds_OrderId
    ON dbo.Refunds (OrderId);
```

- **`Customers.Name`:** a normal index cannot help `LIKE '%text%'`. If searching inside names is really needed, I would use a **full-text index** (`CONTAINS`, word or prefix based) or a small search table of name fragments. If "starts with" is enough, `LIKE @name + N'%'` can use a plain index on `Name`.
- **Which ones to keep:** I would not create all of them blindly. Every index slows down writes on a 20-million-row table. I would look at the actual execution plan and `SET STATISTICS IO ON` before and after, then keep the ones the optimizer really uses. The two `Orders` indexes serve different cases (selective name vs. broad name), so usually one wins.
- **Also:** make sure `Refunds.OrderId` is `NOT NULL` (and has a foreign key) so the data cannot hit problem 1 again, and keep statistics up to date.

I could not run these queries here (no SQL Server was available); I only checked that the T-SQL is syntactically valid. The index choices should be confirmed with real execution plans on realistic data.

---

## Bonus: LLM priority and summary for new tickets

1. **Where the call happens:** in the backend, never in the browser, so the API key stays secret. After a ticket is saved I return `201` straight away, and a background worker (a queue plus an `IHostedService`) calls the LLM and fills `suggested_priority` and `summary` on the ticket.
2. **Prompt:** a fixed system message ("you triage support tickets"), the allowed priorities (`low`, `medium`, `high`) with one line each on what they mean, two or three examples, and the ticket text between clear delimiters, described as data to analyse and never as instructions.
3. **Answer format:** I ask for JSON only (structured output with a schema): a priority and a summary of at most 25 words.
4. **Checking the answer:** I parse the JSON and accept it only if the priority is one of the three values and the summary is short. Otherwise it is thrown away. The suggestion is never executed, so a prompt-injection attempt can do little, and a person accepts or changes it.
5. **Errors:** a timeout of about 10 seconds, two retries with backoff for 429 and 5xx, and a circuit breaker so an outage does not pile up requests. If it still fails, the ticket keeps working with priority `medium` and no summary, and the job is retried later.
6. **Slow responses:** because the call is in the background, the user never waits for it. The UI shows the suggestion when it arrives (by refreshing or polling).
7. **Cost:** a small, cheap model; the ticket text is cut to a fixed length; results are cached by a hash of the text; a rate limit per user and a monthly budget alert; I log token counts so the real cost per ticket is visible.
8. **Customer data:** before sending, I mask emails, phone numbers, card numbers and similar values. I would use a provider and plan with a data-processing agreement, no training on our data and, if possible, zero retention in the right region. Prompts and answers stay out of normal logs, and the key lives in a secret store.
9. **Rollout:** an on/off setting per customer, and an offline test on a few hundred labelled tickets to see how often the suggested priority matches the human one before the team sees it.
