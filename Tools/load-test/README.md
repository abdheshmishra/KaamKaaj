# Load test (step 11.4, D-127)

`run.mjs` checks NFR-PERF-001 at pilot size: about 200 customers using the API at the same moment, with 95% of reads
under 500 ms and 95% of writes under 1 s. It is plain Node 22 with no packages.

What each simulated customer does:
- Signs in with a phone code (read from the development SMS file), accepts the terms and adds an address.
- Then, with a 1–4 s pause between visits, does a mix of things:
  - 75%: looks for a service (free times on a day, then the workers free at one of them). Some of those visits also
    open a worker's profile and free times, and now and then ask for a booking (at most 6 each; the server allows
    10 an hour).
  - 15%: opens their bookings.
  - 5%: notifications.
  - 5%: the category list.

Each customer sends from its own made-up address (`X-Forwarded-For`). The server believes that header only from this
machine itself (D-126), so per-address limits work as they would with real phones.

**Never point it at a real server.** It needs development sign-in codes and the sample data.

## Run it

Use a throwaway database, never the development one. The test leaves 200 customers and over a thousand bookings in it.

1. Build the database and fill it. In Git Bash, from the repository folder:
   `SQLCMD="sqlcmd -S localhost\\SQLEXPRESS -E" bash Database/Scripts/build-database.sh WorkerMarketplace_Load`
   Then, with `ConnectionStrings__WorkerMarketplace` pointing at it and `ASPNETCORE_ENVIRONMENT=Development`:
   `dotnet run --project Backend/src/WorkerMarketplace.API -- seed-dev-data --load-workers 300`
   This adds the 3 sample workers, 300 load workers (each offers every sample service in all 5 sample wards,
   08:00–18:00) and the sample company.
2. Build the server in Release: `dotnet build Backend -c Release`. Start it on that database with
   `ASPNETCORE_ENVIRONMENT=Development` and `Sms__DevFilePath=<a file of its own>`, for example on port 5090:
   `dotnet Backend/src/WorkerMarketplace.API/bin/Release/net9.0/WorkerMarketplace.API.dll --urls http://localhost:5090`
3. Run the test:
   `LOAD_API=http://localhost:5090 LOAD_SMS_FILE=<the same file> node Tools/load-test/run.mjs`

Settings (environment variables):

| Variable | Default | Meaning |
|---|---|---|
| `LOAD_USERS` | 200 | Customers at the same time |
| `LOAD_RAMP_SECONDS` | 60 | All customers sign in within this time |
| `LOAD_STEADY_SECONDS` | 300 | How long all of them keep using the app |
| `LOAD_THINK_MIN_MS` / `_MAX_MS` | 1000 / 4000 | Pause between two visits |
| `LOAD_BOOKINGS_PER_USER` | 6 | Most booking requests per customer |
| `LOAD_PHONE_START` | 9779820000001 | First customer's phone number (+977 98200…) |
| `LOAD_OUT` | load-result.json | Full results |

The script prints, for each kind of request, the count, the 50th, 95th and 99th percentile and the slowest time in
ms, and the answers it got. It exits with 0 when every target is met and no request failed with a server error.

Results and what was fixed: `Documentation/06_Testing/PERFORMANCE_REPORT.md`.
