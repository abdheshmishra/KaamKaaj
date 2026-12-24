# Performance at pilot load (step 11.4, D-127)

Date: 2026-12-24. Targets:
- **NFR-PERF-001**: 95% of API reads under 500 ms and writes under 1 s at pilot load (about 200 people at once).
- **NFR-PERF-002**: the customer website's first screen is usable within 3 s on a mid-range phone on 4G.

**Result: both targets are met.** Two slow spots were found and fixed. A stress test about three times busier than
the pilot still has two slow searches; they are kept under watch (KI-056).

## How it was measured

- **Data** (throwaway database `WorkerMarketplace_Load`, built from the scripts):
  - 303 workers (the 3 sample workers and 300 load workers), each offering every sample service in all 5 sample wards,
    08:00–18:00. So every search compares all 303 workers, more than one ward will have in the pilot.
  - 200 customers.
  - By the end, 5,553 bookings, all still waiting for an answer and so holding their time (the heaviest case for
    search).
- **Load:** `Tools/load-test/run.mjs` (plain Node, no new tools; how to run: its README).
  - 200 customers sign in with phone codes over one minute, then use the app together for 5 minutes.
  - Each visit is a search (75%), the customer's own bookings (15%), notifications or the category list. Some
    searches lead to a worker's profile and free times, and now and then to a booking request.
  - Each customer sends from its own address.
- **Server:** Release build in Development mode (for the sign-in codes), normal logging, SQL Server Express. Everything
  ran on one laptop: the load script, the API and the database share the same processor.
  - SQL Server Express uses at most 4 cores.
  - A real server runs the load generator elsewhere, so these numbers are on the safe side.
- **Pace:**
  - **Pilot pace:** each customer pauses 5–15 s between visits, about 63 requests a second in all. This is the target
    check.
  - **Stress pace:** 1–4 s pauses, about 190 requests a second. This is the headroom check.

## Results

### Pilot pace (the target check): passed

200 customers, 5 minutes, 18,789 requests, **0 server errors**. Times are in milliseconds.

| Request | Count | 50% | 95% | 99% |
|---|---|---|---|---|
| Worker search | 4,426 | 58 | **108** | 142 |
| Free times of a service | 4,426 | 49 | 91 | 116 |
| Booking request (write) | 1,078 | 20 | 58 | 88 |
| Price preview | 1,078 | 16 | 44 | 57 |
| Worker profile | 2,605 | 11 | 41 | 55 |
| A worker's free times | 2,605 | 5 | 18 | 27 |
| Booking detail | 865 | 9 | 31 | 45 |
| My bookings | 865 | 10 | 27 | 37 |
| **All reads** | | | **84** | |
| **All writes** | | | **58** | |

351 of the booking requests got "too many requests" (429). These customers had already sent 6 in the stress run
before it, within the same hour, and the server allows 10 an hour. That is the limit working. 727 bookings were made.

Sign-in, with 200 customers arriving in one minute: send code 93 ms, check code 80 ms, add address 31 ms (95%).

### Stress pace (headroom): about three times the pilot

| Run | What changed | Requests a second | Search 95% | Free times 95% | Reads 95% | Writes 95% | Server errors |
|---|---|---|---|---|---|---|---|
| 1 | Start | 185 | 823 | 594 | 625 | 501 | 0 |
| 2 | + booking time index | 168 | 1,065 | 696 | 827 | 700 | 0 |
| 3 | + 30 s reuse of who offers what | 141 | 4,574 | 2,728 | 2,417 | 1,206 | 0 |
| 4 | + fixed status lists | 193 | 929 | 594 | 594 | 910 | 0 |

Runs 2 and 3 got slower because the machine was busier. Run 3 slowed every request, even ones the change didn't
touch. The real cause was found by timing one search on a quiet machine:
- Before the fix: 102 ms for one search.
- After the fixes: 29 ms. Free times went from 46 ms to 20 ms.

In run 4 the typical search took 212 ms, against 573 ms in run 1, with more requests served. The 95% values in a
stress run on one laptop mostly show the processor queue.

## What was slow and what was fixed

1. **The booking status list was unpacked again for every booking row** (the main cause).
   - The query for workers' booked times sent its fixed status list as a parameter. SQL Server unpacked that list
     once per booking row: 3,622 times for 3,622 bookings, 62 ms of processor time for one search.
   - Fix: fixed lists are now written into the SQL (`EF.Constant`) for search and free times, customers' bookings and
     workers' and companies' job lists. Measured by itself: 62 ms down to about 0 ms of processor time.
   - The same pattern is still in admin pages, background timers and payments (KI-056). They run rarely, so they were
     left for now.
2. **No index for "all bookings in a date window"** (migration 026).
   - Search reads every booking in a date window for all workers of a ward at once. The old index needed one lookup
     per worker and status: 4,964 page reads.
   - Fix: a new index on the slot start that also holds worker, slot end and status: 10 page reads.
3. **Calendars were put together with a search through every list for every worker.**
   - For each of 300 workers, the code scanned the whole list of everyone's hours and bookings: about a million
     comparisons per search.
   - Fix: the lists are now grouped once per request.
4. **The same unchanging rows were read on every search.**
   - Who offers a service in a ward, with their weekly hours and days off, is now kept for 30 seconds for search and
     free times only (`Discovery:BrowseCacheSeconds`, 0 turns it off).
   - Bookings are always read fresh. Booking, accepting and quoting always read everything fresh, so an out-of-date
     list can never let a wrong booking through.
   - Effect: a worker who goes off duty or is suspended can still show in search for up to 30 seconds. Booking them
     is refused.
   - Tests: `Unit/BrowseRosterCacheTests` and `Bookings/BrowseReuseTests`. With reuse on, a booked time disappears at
     once, and a booking re-checks the worker.

## Website first screen (NFR-PERF-002): passed

`npm run perf` in `Frontend/web` (`e2e/first-screen.perf.ts`):
- It opens the built website (not the development server) as a new visitor with nothing cached.
- It uses a Pixel 7 screen and Chrome's 4× slower processor.
- The network is 4G as the Lighthouse mobile test models it: 150 ms round trip, 1.6 Mbit/s down, 750 kbit/s up.
- "Usable" means the search box can be typed in and the service categories from the API are shown.

| Visit | Usable | First paint | Downloaded |
|---|---|---|---|
| 1 (the API had just started) | 2,914 ms | 2,544 ms | 295 KB |
| 2 | 1,819 ms | 1,540 ms | 213 KB |
| 3 | 1,914 ms | 1,600 ms | 213 KB |

All three visits were under 3 s. The first was close (2.9 s) because the API had only just started; a running server
answers at once. If the website grows, look at a smaller first download first (KI-056).

## Run again before going live

- On the real server, run the load script from another machine against a staging copy with the real ward list and
  catalog.
- Run `npm run perf` against the hosted website.
