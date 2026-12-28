# Piece 7: Alert Delivery, API and Security

*Project 2 · Storage Management with Weather Alerts · Draft, December 2026*

## Alert delivery

Clients such as a dashboard or a cold storage’s software get alerts from our API. We use polling: every minute, a client asks for alerts changed since its last check.

| Method | How it works | Cost and trade-off | Decision |
| :--- | :--- | :--- | :--- |
| Polling | The client asks at intervals | Simplest, but many requests find nothing and delay is up to 1 minute | Chosen |
| Webhooks | The API calls the site’s software | Fast, but needs retries, signatures and a reachable address at each site | Not chosen |
| SSE / SignalR | An open connection pushes alerts | Fastest, but connections and reconnections must be managed | Not chosen |

A 1-minute delay is small beside 30-minute sensor readings.

## The delivery problem

**How does a consumer learn of a new alert?** It polls `GET /api/v1/alerts?updatedSince=...` every minute.

**What does it cost?** Assuming 5 client systems and about 200 alerts a day:

| Method | Daily traffic | Delay | What we must build |
| :--- | :--- | :--- | :--- |
| Polling | 7,200 requests, mostly empty | Up to 1 minute | One filtered GET |
| Webhooks | About 200 calls, plus retries | Seconds | Delivery queue, retries, signatures, failure log |
| SSE / SignalR | 5 open connections | Near instant | Connection handling and catch-up after disconnects |

We accept the extra requests, about one every 12 seconds, for a simpler system. A client that was offline asks for what changed. SignalR could be added later for a live dashboard.

## Who sees alerts

| Alert | Who sees it |
| :--- | :--- |
| Warning | Operator of that cold storage |
| Critical | Operator and Regional Manager |
| Critical, not acknowledged in 15 minutes | Flagged as overdue for the Regional Manager |

## What happens after an alert

1. **Open:** the alert is raised.
2. **Acknowledged:** the Operator confirms they have seen it and adds a note.
3. **Action:** staff fix the cause, for example by closing a door or moving a product.
4. **Resolved:** the Operator resolves it. The API refuses if the latest reading is still out of range.

- A forecast alert closes automatically if the threat passes.
- A Regional Manager can override with a written reason, for example when a sensor is faulty.

## Who resolves alerts

The cold storage administrator is treated as the Operator assigned to that cold storage, so no fourth role is added. The Operator resolves alerts for that site.

## REST API contract

| Purpose | Endpoint |
| :--- | :--- |
| Log in | `POST /api/v1/auth/login` |
| Manage master data | `/api/v1/locations`, `/api/v1/rooms`, `/api/v1/products`, `/api/v1/users` |
| Set room requirements | `/api/v1/rooms/{id}/requirements` |
| Record stock | `POST /api/v1/stock-movements` |
| View room stock | `GET /api/v1/rooms/{id}/stock` |
| Receive sensor readings | `POST /api/v1/sensor-readings` |
| List alerts | `GET /api/v1/alerts` |
| Acknowledge an alert | `POST /api/v1/alerts/{id}/acknowledge` |
| Resolve an alert | `POST /api/v1/alerts/{id}/resolve` |

- The alert list filters by room, location, severity, status, date and `updatedSince` for polling.
- Lists are paginated by page number. This is simple, though items can shift between pages.
- Errors use the standard Problem Details format.
- Swagger documents the endpoints and allows testing them with a token.

## Further endpoints

| Purpose | Endpoint |
| :--- | :--- |
| View one alert, its history and triggering reading | `GET /api/v1/alerts/{id}` |
| Manage alert thresholds (Admin only) | `/api/v1/alert-rules` |
| View weather observations, forecasts and their age | `GET /api/v1/locations/{id}/weather` |

## Filtering and pagination

Example: `GET /api/v1/alerts?locationId=3&roomId=12&severity=critical&status=open&from=2026-12-01&to=2026-12-26&page=1&pageSize=20`

- All filters are optional and can be combined.
- The default page size is 20 and the maximum is 100.
- Lists are newest first. Polling requests with `updatedSince` return the oldest change first.
- The response includes `items`, `page`, `pageSize` and `totalCount`.
- Results are limited to the user’s site or region, whatever filter is sent.
- A polling client asks from slightly before its last check, and ignores duplicates using the alert ID and update time. This reduces the risk of missing changes between pages.

## Swagger setup

- The application serves Swagger UI using the `Swashbuckle.AspNetCore` package.
- Swagger defines both JWT bearer and API key authentication, so protected endpoints can be tested.
- Each endpoint shows its request, response and error formats.

## JWT authentication

1. A user sends a username and password to the login endpoint.
2. The API checks the password hash and returns a signed token holding the user ID, role and site or region.
3. The client sends it as `Authorization: Bearer <token>`.
4. The API validates the signature and expiry, then checks permissions.

- After about 30 minutes the user logs in again.
- A missing or invalid token returns 401. A user without permission gets 403.
- The signing key is kept outside the source code.
- A site API key can send stock and sensor data and read that site’s alerts. It cannot acknowledge or resolve them.

## Security

- People log in and receive a JWT from our API, valid for about 30 minutes.
- Sensors and site software use one API key per site, which can be revoked separately.
- All traffic uses HTTPS, passwords are hashed and all input is validated.
- Every request checks the user’s site or region, not only their role.

## Permission matrix

| Action | Operator | Regional Manager | Admin |
| :--- | :--- | :--- | :--- |
| View rooms and alerts | Own site | Own region | All |
| Record stock | Own site | Own region | All |
| Acknowledge and resolve alerts | Own site | Own region | All |
| Override a resolve check | No | Own region | All |
| Change room requirements | No | Own region | All |
| Manage users and master data | No | No | All |
