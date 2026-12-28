# Piece 5: Weather Ingestion, Scaling and Third-Party Resilience

*Project 2 · Storage Management with Weather Alerts · Draft, December 2026*

## Weather API

We use Open-Meteo. It needs no key on the free tier, which is for non-commercial use and allows fewer than 10,000 calls a day, 5,000 an hour and 600 a minute. We assume a real company would buy a paid plan. OpenWeatherMap was the alternative, and it needs an API key.

## Scheduler

We use the built-in .NET `BackgroundService`, running as one separate worker so that several API copies do not fetch the same weather. It is simple but has no job history or dashboard. Quartz.NET needs more setup, and Hangfire needs its own job storage.

## Calls per day

Weather is fetched once per city and applied to every room there.

| Approach | Calculation | Calls per day |
| :--- | :--- | :--- |
| Per room | 200 rooms × 24 | 4,800 |
| Per city | 10 cities × 24 | 240 (95% fewer) |

## Scaling

| What is added | Extra weather calls a day | What else grows |
| :--- | :--- | :--- |
| A room in an existing city | 0 | 48 sensor readings |
| A cold storage in an existing city | 0 | Its rooms’ readings |
| A new city | 24 | Stored weather rows |

At 100 cities and 2,000 rooms there are 2,400 weather calls and about 250,000 new rows a day. Hourly fetching fits the free daily limit up to roughly 400 cities, with little room for retries near that number.

1. **First:** add database indexes, insert readings in batches and archive old data.
2. **Then:** run several copies of the API.
3. **Later:** put a queue in front of sensor readings to absorb bursts.

## When the weather API fails

We use the `Microsoft.Extensions.Http.Resilience` package.

| Step | Rule |
| :--- | :--- |
| Timeout | Each attempt waits at most 10 seconds |
| Retry | 3 retries, after about 2, 4 and 8 seconds |
| Retry only | Timeouts, network errors, server errors and too many requests |
| Circuit opens | Half or more of at least 5 attempts fail within 1 minute |
| Pause | No calls for 5 minutes, then one test call |

Bad data for one city is logged and skipped. If the whole provider is down, the circuit pauses all cities.

## Old data

| Data | Stale after | Effect |
| :--- | :--- | :--- |
| Current weather | 2 hours | No new weather alerts from it |
| Forecast | 6 hours | No new forecast alerts from it |

- One “weather data unavailable” notice is raised per city, not per room.
- Existing alerts stay open and sensor alerts continue.
- The next successful fetch clears the notice.
- Missing weather data never means there is no risk.

## Ingestion flow

1. At each interval, the worker loads the cities that have rooms, with their coordinates.
2. It makes one call per city for current weather and the 48-hour forecast, with times requested in UTC.
3. It checks that temperature and humidity are present and within believable limits.
4. It stores what it fetched, marked as current or forecast, with the city, the time it applies to and the time it was fetched.
5. A unique key on city, type, applicable time and fetch time prevents saving one response twice.
6. It runs the rules for every room in that city.

- The interval is a configuration setting and defaults to 1 hour.
- Current values from Open-Meteo are model estimates, not measurements at the site.

## HTTP client strategy

The worker uses a typed client created by `IHttpClientFactory`, behind a weather provider interface. This reuses connections, keeps the retry rules in one place and lets us replace the provider or fake it in tests.

## Third-party failure: our answers

- **It is slow.** Each attempt times out after 10 seconds.
- **It rate-limits us.** We wait for the time the provider asks, if it gives one, and otherwise increase the gaps. Per-city fetching keeps us far below the limit.
- **It is down.** The circuit breaker pauses calls, and each city’s notice shows the last successful fetch.
- **Do we serve stale data?** Yes, labelled with its age. It becomes worse than nothing for raising new alerts after 2 hours (current) or 6 hours (forecast), because it could suggest conditions that have changed.

## Component diagram

*One worker fetches weather; the API serves everyone else*

```mermaid
flowchart TB
    OM["Open-Meteo API"]
    RP["Resilience pipeline<br/>(timeout, retry, breaker)"]
    WW["Weather worker<br/>(BackgroundService, per city)"]
    API["REST API"]
    DB["Database"]
    RE["Rule engine"]
    EXT["Sensors, site software, dashboards"]

    WW --> RP
    RP --> OM
    WW -->|"stores weather"| DB
    WW -->|"evaluate"| RE
    API <--> DB
    RE <--> DB
    EXT --> API
    API -->|"new sensor reading: evaluate"| RE
```

The weather worker is separate from the API, so adding API copies does not repeat weather calls.
