# ARCHITECTURE SPECIFICATION — PIECE 6: Rule Engine, Forecast-vs-Actual & Anti-Storm Lifecycle

*DI-322 Web Technologies — Project 2: Storage Management with Weather Alerts*
*Prepared as an independent architectural contribution for integration into the group specification.*

## Document status and design assumptions

This document proposes the design for Piece 6. The lecturer’s specification requires alert rules, Warning and Critical severities, forecast-versus-actual handling, and an `Open → Acknowledged → Resolved` alert lifecycle. Specific thresholds, recovery periods, database constraints and class names below are architectural proposals that the group must confirm with the owners of Pieces 1–5 and 7.

## 1. Introduction

### 1.1 Purpose

The Rule Engine is the decision-making component of the weather-alert system. It receives stored `WeatherReading` records, evaluates them against applicable `AlertRule`s and storage requirements, and creates, updates or resolves alerts.

### 1.2 Architectural objectives

- Evaluate weather readings against applicable rules and requirements.
- Support at least `Warning` and `Critical` severity levels.
- Distinguish forecast-based alerts from actual-observation alerts.
- Prevent duplicate alerts for a continuing condition.
- Support human acknowledgement without treating acknowledgement as resolution.
- Resolve alerts when their triggering conditions are no longer valid.
- Preserve enough evidence to explain historical alert decisions.
- Prevent concurrent workers from creating duplicate active alerts.

## 2. Decision One — AlertRule design and evaluation strategy

### 2.1 Architectural decision

Use a database-driven rule engine. Rules are stored as data rather than hardcoded throughout the application. The application loads active rules and evaluates them against weather readings.

### 2.2 Proposed AlertRule structure

| Field | Suggested type | Purpose |
| :--- | :--- | :--- |
| `RuleId` | INT / identity | Primary key. |
| `RuleName` | VARCHAR | Human-readable rule name. |
| `Metric` | VARCHAR / enum | Temperature or humidity. |
| `Operator` | VARCHAR / enum | `GreaterThan`, `LessThan`, etc. |
| `Threshold` | DECIMAL | Numeric trigger threshold. |
| `Severity` | VARCHAR / enum | `Warning` or `Critical`. |
| `EvaluationSource` | VARCHAR / enum | `Forecast`, `Actual` or `Both`. |
| `IsActive` | BOOLEAN | Whether the rule is enabled. |
| `CreatedAt` / `UpdatedAt` | UTC timestamp | Rule audit timestamps. |

### 2.3 Illustrative rules

| Rule | Condition | Example threshold | Severity |
| :--- | :--- | :--- | :--- |
| High temperature warning | Temperature > | 35°C | Warning |
| High temperature critical | Temperature > | 40°C | Critical |
| Low temperature warning | Temperature < | 5°C | Warning |
| High humidity warning | Humidity > | 65% | Warning |
| High humidity critical | Humidity > | 80% | Critical |

*These values are examples only, not values prescribed by the project brief. The group must choose thresholds based on its defined storage scenarios and requirements.*

### 2.4 Evaluation sequence

1. Receive a newly stored `WeatherReading`.
2. Identify the location associated with the reading.
3. Find the storage rooms belonging to that location.
4. Load the applicable room requirements and, where relevant, product requirements.
5. Load active rules applicable to the room and reading source.
6. Evaluate the metric, operator and threshold.
7. Determine the severity and pass the result to the Alert Lifecycle Manager.

### 2.5 Justification and limitation

Database-driven rules allow threshold changes without changing application code and improve maintainability. However, outdoor weather is an indicator of environmental risk, not proof of an indoor storage violation. Without indoor sensors, the system must not claim that room temperature or humidity has exceeded its limits.

## 3. Decision Two — Relationship between weather and storage requirements

Weather conditions will be evaluated in the context of the room’s applicable storage requirements and, where the agreed business policy requires it, the requirements of products stored in that room. The engine must distinguish room requirements, product requirements and external weather conditions.

### 3.1 Example

A room requires an indoor temperature between 2°C and 6°C. An outdoor forecast predicts 42°C. The engine may raise an environmental-risk alert if an applicable heat-risk rule is triggered. It must not state that the indoor room temperature is 42°C.

### 3.2 Justification

This avoids unsupported conclusions from external weather data while allowing the system to identify conditions that may increase cooling or humidity-management risks. Product-versus-room precedence must follow the policy agreed in Piece 1.

## 4. Decision Three — Forecast versus actual observation

### 4.1 Architectural decision

Support both forecast-based and actual-observation-based alerts, but keep their source types distinct. A forecast represents expected future conditions; an actual observation represents weather reported as occurring or recently measured by the provider.

### 4.2 Source behaviour

| Source | Meaning | Purpose | Example message |
| :--- | :--- | :--- | :--- |
| Forecast | Expected future weather | Early warning and preparation | Extreme outdoor heat is forecast; prepare and inspect the cooling system. |
| Actual | Observed/reported weather | Identify current environmental risk | Extreme outdoor heat is being observed; check cooling-system performance. |

### 4.3 Severity policy

Severity should depend on the applicable risk threshold, not automatically on whether the source is forecast or actual.

| Reading source | Moderate risk | Extreme risk |
| :--- | :--- | :--- |
| Forecast | Warning | Critical |
| Actual observation | Warning | Critical |

### 4.4 Forecast expiration and correction

Each forecast alert must be associated with the forecast reading and its applicable time window. If the forecast proves wrong or expires without the predicted condition occurring, resolve the forecast alert with a reason such as `ForecastInvalidated` or `ForecastExpired`. Preserve the original reading, alert, resolution timestamp and reason. Do not create an actual-observation alert unless an actual reading independently triggers a rule.

### 4.5 Justification

Separate source handling provides early warnings without presenting predictions as confirmed facts. It also makes historical investigations more accurate.

## 5. Decision Four — Alert lifecycle state machine

Every alert follows three primary states: `Open`, `Acknowledged` and `Resolved`.

| State | Meaning |
| :--- | :--- |
| `Open` | A dangerous condition has been detected and an alert has been created. |
| `Acknowledged` | An authorized user has seen and acknowledged the alert; the condition may still be active. |
| `Resolved` | The triggering condition is no longer active or the alert has been invalidated under the resolution policy. |

### 5.1 Allowed transitions

| Transition | Trigger |
| :--- | :--- |
| `Open → Acknowledged` | An authorized operator or manager acknowledges the alert. |
| `Open → Resolved` | The condition meets recovery criteria, or the forecast is invalidated/expired. |
| `Acknowledged → Resolved` | The condition meets recovery criteria, or the forecast is invalidated/expired. |

Acknowledgement is not resolution. An acknowledged alert remains active until the underlying condition meets the defined resolution criteria.

### 5.2 State machine diagram

```text
[Dangerous condition detected]
        |
        v
       OPEN
      /    \
     /      \  [Condition safe / forecast invalid]
[User acknowledges]   |
   /          \       |
  v            \      v
ACKNOWLEDGED --------> RESOLVED
    [Condition safe / forecast invalid]
```

Resolved alerts are retained as historical records. They are not silently reopened when a later incident occurs; a new alert episode is created.

## 6. Decision Five — Anti-storm and deduplication strategy

### 6.1 Problem

If weather is evaluated every 15 minutes, a four-day heatwave produces `4 × 24 × 4 = 384` evaluations. Creating a new alert for every evaluation would generate hundreds of duplicate alerts for one incident.

### 6.2 Architectural decision

Use active-alert deduplication with the proposed identity: `RoomId + RuleId + SourceType`. This identifies an alert episode for a particular room, rule and source.

### 6.3 Deduplication behaviour

| Situation | Expected behaviour |
| :--- | :--- |
| No existing active alert | Create a new `Open` alert. |
| Same identity; `Open` alert exists | Update the existing alert; do not create another. |
| Same identity; `Acknowledged` alert exists | Update evaluation details while preserving `Acknowledged` state. |
| Same room/rule but different source | Treat forecast and actual as independently identifiable alerts. |
| Existing alert is `Resolved` | Allow a new alert episode if the condition returns. |

### 6.4 Database-level protection

Deduplication must not rely only on an application-level check. Concurrent workers may both check for an active alert before either inserts one. Use a transaction and a database-level uniqueness mechanism, such as a filtered unique index over active alert identities where supported. Handle a duplicate-key conflict by retrieving the existing active alert. The exact implementation depends on the database selected in Piece 2.

### 6.5 Recovery thresholds and hysteresis

Use separate activation and recovery thresholds where appropriate. For example, activate a critical heat alert above 40°C and resolve it only after readings remain below 37°C for two consecutive evaluations. These values are illustrative. The group must agree on suitable recovery thresholds and confirmation periods.

Hysteresis prevents repeated opening and resolving when measurements fluctuate around a single threshold. Missing or stale weather data must not automatically be treated as evidence that a dangerous condition has become safe.

## 7. Decision Six — Auditability and historical rule configuration

### 7.1 Architectural decision

Preserve the original `WeatherReading` that caused an alert and preserve the rule configuration used when the alert was raised. Historical alert records must not be overwritten merely because the current rule configuration changes.

### 7.2 Proposed Alert fields

| Field | Purpose |
| :--- | :--- |
| `AlertId` | Unique alert identifier. |
| `RoomId` | Affected room. |
| `RuleId` | Rule responsible for the alert. |
| `WeatherReadingId` | Exact reading that triggered the alert. |
| `SourceType` | `Forecast` or `Actual`. |
| `Severity` | `Warning` or `Critical`. |
| `Status` | `Open`, `Acknowledged` or `Resolved`. |
| `TriggerThreshold` | Threshold used when alert was raised. |
| `RaisedAt` | Alert creation time. |
| `AcknowledgedAt` | Time of acknowledgement, if any. |
| `ResolvedAt` | Time of resolution, if any. |
| `ResolutionReason` | Reason for closing the alert. |

### 7.3 AlertAcknowledgement

Preserve `AlertId`, `UserId`, acknowledgement timestamp and optional note. This records who acknowledged the alert and when.

### 7.4 Rule versioning

Use immutable rule versions or store a snapshot of the rule configuration used at alert creation. This prevents a later threshold change from distorting the explanation of an older alert.

## 8. Rule Engine evaluation flow

```text
New WeatherReading stored
          |
    Identify location
          |
  Find rooms in location
          |
Load applicable requirements
          |
   Load active AlertRules
          |
 Evaluate weather conditions
          |
      Dangerous?
       /      \
      No       Yes
      |         |
Check recovery  Identify Room + Rule + Source
      |         |
Recovery met?   Existing active alert?
  /     \        /       \
Yes     No     Yes       No
 |       |      |         |
Resolve Keep   Update   Create Open
 alert  state  existing   alert
  \      |      |         /
   \     |      |        /
    Preserve audit history
```

## 9. Proposed application responsibilities

| Component | Responsibility |
| :--- | :--- |
| `RuleEvaluationService` | Coordinates evaluation of weather readings against rules. |
| `AlertRuleService` | Retrieves and manages applicable rule configurations. |
| `AlertDeduplicationService` | Finds an existing active alert for a deduplication identity. |
| `AlertLifecycleService` | Enforces acknowledgement, recovery and resolution transitions. |
| `AlertRepository` | Reads and writes alert records through Dapper. |
| `AlertRuleRepository` | Reads rule configurations through Dapper. |

These are proposed service boundaries and must be coordinated with Piece 3. Database access remains behind repository interfaces and uses Dapper, as required by Project 2.

## 10. Test scenarios and expected results

| Test | Input situation | Expected result |
| :--- | :--- | :--- |
| T01 | Weather is within safe thresholds. | No new alert. |
| T02 | Forecast predicts moderate environmental risk. | Warning forecast alert. |
| T03 | Forecast predicts extreme environmental risk. | Critical forecast alert. |
| T04 | Actual observation indicates moderate risk. | Warning actual alert. |
| T05 | Actual observation indicates extreme risk. | Critical actual alert. |
| T06 | Same dangerous condition is evaluated repeatedly. | Existing alert updated; no duplicate. |
| T07 | Operator acknowledges an `Open` alert. | Status changes to `Acknowledged`. |
| T08 | Condition continues after acknowledgement. | Alert remains `Acknowledged`. |
| T09 | Forecast proves incorrect. | Forecast alert resolved with a reason. |
| T10 | Condition satisfies sustained-safe recovery criteria. | Alert resolved. |
| T11 | Danger returns after resolution. | New alert episode created. |
| T12 | Two workers evaluate the same condition simultaneously. | Only one active alert exists. |
| T13 | Rule threshold changes. | Historical alert retains original configuration. |
| T14 | Historical alert is investigated. | Original reading and rule information are available. |

## 11. Integration requirements with other pieces

| Piece | Required coordination |
| :--- | :--- |
| Piece 1 — Scope | Confirm product-versus-room precedence and environmental-risk assumptions. |
| Piece 2 — Database | Confirm transaction and filtered-uniqueness support. |
| Piece 3 — Application Architecture | Agree on service interfaces, dependency boundaries and transaction handling. |
| Piece 4 — Data Model | Agree on `AlertRule`, `Alert`, `AlertAcknowledgement` and `WeatherReading` relationships. |
| Piece 5 — Weather Ingestion | Agree on reading format, source type, validity window and evaluation trigger. |
| Piece 7 — API and Security | Agree on alert states, acknowledgement permissions and exposed alert information. |
| Piece 8 — Final Blueprint | Integrate the decisions and diagrams into the final architecture specification. |

## 12. Risks and mitigation

| Risk | Potential impact | Mitigation |
| :--- | :--- | :--- |
| Incorrect thresholds | False or missed alerts. | Review thresholds against agreed storage requirements. |
| Forecast inaccuracies | Unnecessary or misleading alerts. | Forecast expiration and invalidation policy. |
| Duplicate evaluations | Alert storms. | Active-alert deduplication. |
| Simultaneous workers | Duplicate records. | Transactions and database-level uniqueness. |
| Threshold fluctuations | Repeated state changes. | Hysteresis and sustained-safe checks. |
| Incorrect room-weather association | Wrong rooms alerted. | Validate location relationships. |
| Rule changes | Incorrect historical interpretation. | Rule snapshots or immutable versions. |
| Missing or stale weather data | False resolution. | Do not resolve solely because readings are missing or stale. |

## 13. Final architectural decisions summary

| Area | Proposed design |
| :--- | :--- |
| Rule storage | Database-driven `AlertRule`s. |
| Rule evaluation | Dedicated `RuleEvaluationService`. |
| Evaluation inputs | Weather readings and applicable storage requirements. |
| Severity levels | `Warning` and `Critical`. |
| Weather sources | `Forecast` and `Actual Observation`. |
| Forecast correction | Resolve invalidated or expired forecast alerts with a reason. |
| Deduplication | `RoomId + RuleId + SourceType` for active alerts. |
| Alert states | `Open`, `Acknowledged` and `Resolved`. |
| Recovery | Hysteresis and sustained-safe evaluations. |
| Repeated incidents | New alert episode after resolution. |
| Concurrency | Transactions and database-level uniqueness. |
| Audit | Preserve original reading and rule configuration. |

## 14. Conclusion

The proposed Rule Engine provides a structured approach to evaluating environmental conditions and managing alerts. Database-driven rules provide flexibility, while separate forecast and actual processing ensures that predictions are not confused with observations. The alert lifecycle separates detection, human acknowledgement and resolution. Active-alert deduplication, hysteresis and database-level concurrency protection reduce alert storms and preserve reliable incident history.

Before implementation, the group should confirm requirement precedence with Piece 1, schema and historical fields with Piece 4, and weather-source semantics and validity windows with Piece 5.
