**DI-322 WEB TECHNOLOGIES --- SEMESTER PROJECTS AND SPECIFICATIONS**

*Three projects • groups of up to five • one deadline: Tuesday 22
December 2026, 11:59 pm*

**Choosing your project**

There are three projects. They are not easy, medium and hard versions of
the same thing --- they point in three different directions, and you
should pick the one that matches the engineer you want to become.

  ---------------- ------------------------------ ------------------------
  **Project**      **For the student who wants    **You will spend most of
                   to**                           your time on**

  1 --- Web API    Know the web itself deeply --- The request pipeline,
  framework        HTTP, APIs, how a framework    middleware, packaging,
                   works from the inside rather   and the contract an API
                   than only how to use one.      presents to its callers.

  2 --- Storage    Become an application          The data model, the
  and weather      architect --- decide the       architecture, the
  alerts           database and the structure of  diagrams, and the design
                   a system before any code is    decisions behind them.
                   written, and make it scalable  
                   and maintainable.              

  3 --- Field      Build complete applications    screens, user
  force full stack end to end, with an interface  experience, and joining
                   people enjoy using, that meet  a working frontend to a
                   a real business need.          working backend.
  ---------------- ------------------------------ ------------------------

Project 2 carries the most business complexity. Project 3 is
deliberately lighter on business rules, because its marks are in the
interface and the completeness of the whole stack, not in the difficulty
of the domain. Project 1 is narrow but deep.

**Groups and registration**

> • A group may have up to five members. Four is fine. Fewer than three
> only with my permission.
>
> • Your CR will collect all groups in a single Excel file and send it
> to me on WhatsApp. One file for the whole class, not one message per
> group.
>
> • The Excel must have one row per student, with: group number, student
> name, roll number, and the project number that group has chosen.
>
> • Send it as early as you can. Work out your group and your project
> this week rather than in the last fortnight.

**Deadline**

There is one deadline. Everything is due on Tuesday 22 December 2026 at
11:59 pm. There are no extensions. Demonstration slots will be announced
separately and will take place after the deadline; by then your
repository is already frozen and nothing you add afterwards is marked.

**What every group submits**

> • A specification document for your system --- what it does, who uses
> it, what is in scope, what is deliberately out of scope, and the
> assumptions you made. Your project\'s specification in this handout
> tells you the minimum it must cover.
>
> • An architecture diagram as a picture, not a description in words. A
> tool such as draw.io, Miro, Lucidchart is preferred.
>
> • The source code in a Git repository with its commit history intact.
> Keep it open source, do not push anything critical i.e. your password
> etc.
>
> • A README that lets me clone the repository and run the system on a
> clean machine, including how to create the database.
>
> • Live API documentation served by the application itself through
> Swagger. Not written out by hand in Word.
>
> • A one-page contribution statement in document in the source code,
> stating which parts each person built.
>
> • A demonstration of 5 to 10 minutes, followed by individual
> questions.

**Marking**

  ---------------- ------------------------------------------------ -----------
  **Area**         **What is being judged**                         **Marks**

  Architecture and Layering, separation of concerns, and the reason 25
  design           behind each choice. A clean design with fewer    
                   features beats a messy one with more.            

  Working          The code runs, the main paths work end to end,   25
  implementation   and errors are handled rather than crashing the  
                   application.                                     

  Documentation    Specification, architecture diagram, API         20
  and diagrams     documentation, and setup instructions a stranger 
                   can follow.                                      

  Thinking beyond  Problems the group found for themselves and what 15
  the brief        they did about them. This is where the top       
                   grades live.                                     

  Demonstration    Each member explains the part they built and     15
  and viva         answers questions on it. Marked individually.    

  **TOTAL**                                                         **100**
  ---------------- ------------------------------------------------ -----------

**The viva rule --- read this carefully**

Marks are individual, and the viva decides them. In the viva you will be
asked about the part of the system you claim to have built. If you
cannot explain how your own area works, why it is built the way it is,
or what would break if a piece of it were removed, you will be marked
zero for that work --- regardless of whether the code runs, and
regardless of what your group\'s contribution statement says.

This applies to every member independently. A group can contain a
student who scores highly and a student who scores zero on the same
submission. Do not put your name against work you have not understood.

**Tools and AI assistance**

Beyond the technologies named as mandatory in your project, use any
library, package or tool you find helpful. You do not have to write
everything yourself.

You may use AI assistants and I assume you will. The viva is where that
is tested. Code you generated and then understood is completely
acceptable. Code you generated and cannot explain earns you nothing, and
under the rule above will earn you zero for that area. Use the tools to
go faster, not to skip the learning.

**PROJECT 1 --- SPECIFICATION: A WEB API FRAMEWORK ON TOP OF ASP.NET
CORE**

*Mandatory: .NET Core (C#). Database, packaging and everything else is
your choice.*

**Who this is for.** Students who want to become genuinely strong on web
APIs. By the end of this project you should understand the request
pipeline, middleware ordering, model binding, filters, dependency
injection and API contracts better than someone who has only consumed
them.

**The problem**

Every team that starts a new ASP.NET Core project rewrites the same
scaffolding: the same error handling, the same logging, the same
validation plumbing, the same pagination, the same API key checks, the
same health endpoint. It gets copied from the last project and it
drifts.

Build a reusable framework that sits on top of ASP.NET Core and removes
that repetition. A developer installs your package, writes a few lines
in Program.cs, and gets all of it. Your framework is the product; the
sample API exists only to prove the framework works.

**Required modules**

Each module below is mandatory. The acceptance criterion is what I will
check.

  ---------------- ------------------------------------ -----------------------
  **Module**       **What it must do**                  **How I will check it**

  M1 Setup         One call to register and one to      I read Program.cs of
                   activate, e.g.                       the demo API. If it is
                   builder.AddFramework(opt =\> \...)   longer than about
                   and app.UseFramework(). Options are  fifteen lines, the
                   bound from appsettings.json.         module has failed.

  M2 Response      Every successful response has the    Call three unrelated
  envelope         same shape, carrying the data, a     endpoints and compare
                   success flag and a correlation id.   the responses.

  M3 Error         No unhandled exception reaches the   I will make an endpoint
  handling         client as a stack trace. Failures    throw deliberately.
                   return a consistent problem shape    
                   with the correlation id, and are     
                   logged against that id.              

  M4 Validation    Input is validated before the        Post an invalid body
                   handler runs; failures return 400    and read the response.
                   with field names and reasons, in     
                   your error shape.                    

  M5 Query         Pagination, filtering and sorting    Compare two list
  features         obtained by declaring intent, not by endpoints: neither
                   writing query-string parsing in each should repeat the
                   controller. Page metadata is         logic.
                   returned.                            

  M6               API key or JWT, switched on and      Call a protected
  Authentication   configured without touching          endpoint with and
                   framework code.                      without credentials.

  M7 Rate limiting Per-client limits from               I will exceed the
                   configuration, returning 429 with    limit.
                   the correct headers when exceeded.   

  M8 Observability Request logging with method, path,   Read the log output
                   status and duration; a health        during the demo.
                   endpoint; both free on install.      

  M9 Documentation Swagger generated automatically and  Open the Swagger page
                   reflecting your envelope and error   and compare it with a
                   shape, so the published contract     real response.
                   matches reality.                     

  M10 Packaging    Delivered as a NuGet package. A      The demo API must
                   local .nupkg file is acceptable. It  reference it as a
                   is installed, not copied in as       package.
                   source.                              
  ---------------- ------------------------------------ -----------------------

**The demonstration API**

Build one small API using nothing but your framework: at least two
related resources, a real database, full CRUD, with list endpoints that
page, filter and sort. Its controllers should be almost empty. That
emptiness is the evidence.

**Your specification document must contain**

> • The repetition you set out to remove, and why you chose those items
> and not others.
>
> • One module-by-module table of what the framework provides and what
> configuration each module accepts.
>
> • A pipeline diagram showing where each of your components sits in the
> request path, and why the order is what it is.
>
> • Your versioning promise: what a future release of your framework may
> and may not change.
>
> • What is deliberately out of scope.

**Problems I have left for you**

These decide whether this is a framework or a folder of helper classes.
Address each in your specification, and implement what you can.

> • **Escape hatches.** A framework that cannot be switched off is a
> cage. How does a developer override one of your behaviours for a
> single endpoint without abandoning the whole framework?
>
> • **Overhead.** You add middleware to every request. Measure it. The
> same endpoint with and without your framework, under load. Report the
> numbers honestly, including if they are bad.
>
> • **Prove the claim.** Write the same small API twice, once in plain
> ASP.NET Core and once with your framework, and show the files and line
> counts side by side.
>
> • **Breaking changes.** A team is on version 1.0 and you ship 1.1.
> Which changes break their build? What is your rule for that?
>
> • **The exit.** Your framework will eventually be wrong about
> something. Is there a documented way out, or must the team fork you?
>
> *You are not rebuilding ASP.NET Core, and a group that tries will
> fail. Remove the repetition that genuinely hurts, do it properly, and
> write down what you left alone.*

**PROJECT 2 --- SPECIFICATION: STORAGE MANAGEMENT WITH WEATHER ALERTS**

*Mandatory: .NET Core (C#) with Dapper for data access. Database engine,
scheduling, messaging and everything else is your choice.*

**Who this is for.** Students who want to become application architects.
The skill being built here is deciding the database and the shape of the
system before writing code, and defending those decisions. This project
has the heaviest business complexity of the three, and the architecture
is worth more than the feature count.

**The problem**

A company runs cold storage rooms in several cities across the country.
Each room holds stock that must stay within a temperature and humidity
range. The rooms sit in different climates, and the weather outside
affects what happens inside.

The system tracks the rooms and their contents, and pulls weather data
for each room\'s location on a schedule from a public weather API. When
incoming weather threatens a room\'s contents --- a heatwave forecast
for a room already near its upper limit, a cold snap, a humidity spike
--- an alert is raised and published over an API endpoint for other
systems to consume.

**Design before code**

Architecture is the graded centre of this project. Your submission must
show that the design came first: the specification and the diagrams
describe the system, and the code follows them. Where the build departed
from the design, write down what changed and why. Changing your mind for
a stated reason is engineering and costs you nothing; an undocumented
divergence costs you a lot.

**Diagrams required**

> • A component diagram: the API, the scheduler or worker, the rule
> engine, the database, and anything else, with the flow between them.
>
> • An entity relationship diagram of the database, with keys and
> relationships.
>
> • An application architecture diagram of layering and relationships of
> code classes.

**Required data model**

These are the minimum entities. Add your own, name them as you prefer,
and justify any you drop.

  ---------------------- --------------------------------------------------------
  **Entity**             **Must hold at least**

  Location / City        Name, coordinates, and whatever your weather provider
                         needs to identify the place.

  StorageRoom            Name, the location it belongs to, capacity, and its
                         current operational status.

  RoomRequirement        For a room: minimum and maximum temperature, minimum and
                         maximum humidity, and the date the requirement took
                         effect.

  Product                Name, unit of measure, and the storage conditions the
                         product itself demands.

  StockMovement          Product, room, quantity, direction in or out, timestamp,
                         and who recorded it. Current stock is derived from
                         movements, never edited directly.

  WeatherReading         Location, the time the reading applies to, the time it
                         was fetched, temperature, humidity, and whether it is an
                         observation or a forecast.

  AlertRule              The condition being watched, the threshold, the severity
                         it raises, and whether it is active.

  Alert                  Room, the rule that fired, severity, the time raised,
                         current state (open, acknowledged, resolved), and a link
                         to the weather reading that caused it.

  AlertAcknowledgement   Alert, the user who acknowledged it, the time, and an
                         optional note.

  User and Role          Enough to support at least room operator, regional
                         manager and administrator.
  ---------------------- --------------------------------------------------------

**Required functionality**

> • **Master data.** Full management of locations, rooms, room
> requirements and products.
>
> • **Stock.** Record stock in and out; show current contents of a room
> at any moment, derived from movements.
>
> • **Weather ingestion.** A scheduled job that fetches weather for
> every location at a configurable interval and stores what it fetched.
>
> • **Rule evaluation.** Evaluate stored weather against each room\'s
> requirements and raise alerts with severity levels. At minimum:
> warning and critical.
>
> • **Alert API.** Endpoints to list open alerts, filter by room,
> location, severity and date, acknowledge an alert, and resolve one.
>
> • **Security.** Token authentication with roles that restrict
> something real: a room operator must not be able to do what an
> administrator can.
>
> • **Data access.** All data access through Dapper, in a repository
> layer that the rest of the application depends on through interfaces.
>
> • **Documentation.** Swagger documentation, served by the application.

**Your specification document must contain**

> • Scope and out-of-scope, written plainly.
>
> • The data model, with a reason for each of your main design
> decisions.
>
> • Your technology choices --- database engine, scheduler, HTTP client
> strategy --- each with a sentence saying why.
>
> • Your alerting rules: exactly what condition raises what severity.
>
> • A written answer to every question in the section below, including
> the ones you did not implement.
>
> • The risks you can see in this system and what you would do about
> them.

**Problems I have left for you**

I described this system in a few paragraphs, and real requirements
arrive exactly like that --- incomplete. Finding a hole I did not list
is worth more than solving one I did.

> • **The third party fails.** The weather API is outside your control.
> It will be slow, it will rate-limit you, and it will be down. What
> happens during an outage? Do you serve stale data, and at what age
> does stale become worse than nothing?
>
> • **Alert storms.** A heatwave lasting four days must not produce four
> hundred identical alerts. Define when an alert is raised, when it
> repeats, when it is considered resolved, and how a human acknowledges
> one.
>
> • **Forecast versus actual.** A forecast is not a measurement. Do you
> alert on what is predicted, on what is happening, or on both
> differently? What happens to an alert raised from a forecast that
> proves wrong?
>
> • **Time zones.** Rooms are in different cities and the provider
> returns times in its own zone. Get this wrong and alerts fire at the
> wrong hour. State how you store time and why.
>
> • **Delivery.** How does a consumer learn of a new alert --- do they
> poll you, and how often, or do you push to them? Justify the choice
> and state what it costs.
>
> • **Scale.** One weather call per room per interval. With two hundred
> rooms, what is that in calls per day, and how would you reduce it?
> Rooms in one city do not need separate calls.
>
> • **Audit.** An inspector asks why an alert fired on a particular
> night three months ago. Can your system answer? Keeping the reading
> that triggered each alert is cheap now and impossible later.
>
> *Write down what you decided for each of these even where you ran out
> of time to build it. A documented decision not to build something
> earns marks. Silence earns none.*

**PROJECT 3 --- SPECIFICATION: FIELD FORCE SCHEDULING AND TRACKING**

*Mandatory: Angular frontend; .NET Core (C#) with Dapper and MySQL
backend. Everything else is your choice.*

**Who this is for.** Students who want to build complete applications
that people actually enjoy using. The business rules here are
deliberately simpler than in Project 2. Your marks come from a finished,
polished product across the whole stack --- a clean interface, sensible
flows, and a frontend and backend that fit together properly.

**The problem**

A company sends staff out to customer sites --- engineers, surveyors,
agronomists, inspectors, whichever you prefer. Someone in an office
plans who goes where each day. The staff work from their phones: they
see their jobs, travel to the site, and record what they did. The office
needs to see where everyone is and whether the day is going to plan.

Keep the business rules simple. A job belongs to one staff member on one
date. There is no skills matching, no route optimisation, no billing.
Build that core properly and make it a pleasure to use.

**Required data model**

  ------------------ --------------------------------------------------------
  **Entity**         **Must hold at least**

  User               Name, login credentials, role (planner, field staff,
                     administrator), and active status.

  Customer           Name and contact details.

  Site               The customer it belongs to, address, and coordinates for
                     the map.

  Job                Title, description, the site, the date, a time window,
                     priority, the assigned staff member, and its current
                     status.

  JobStatusHistory   Job, old status, new status, who changed it and when.
                     The status trail is never overwritten.

  JobReport          Job, notes recorded on site, one or more photos, and a
                     customer signature image.

  LocationPing       Staff member, coordinates, timestamp, and optionally
                     accuracy. Recorded only while on duty.
  ------------------ --------------------------------------------------------

**Job status flow**

A job moves through: Created --- Assigned --- Started --- Completed, or
Failed with a reason. Draw this as a state diagram and enforce it in the
API: a completed job must not be startable because somebody sent the
wrong request.

**Required screens**

**Office side (web)**

> • Login, with the correct landing page for the role.
>
> • Manage staff, customers and sites.
>
> • Create a job and assign it to a staff member for a date and time
> window.
>
> • A day view and a week view of who is doing what, with unassigned
> jobs clearly visible.
>
> • A live map showing where field staff currently are and which job
> each is on.
>
> • A dashboard: jobs completed today, jobs in progress, jobs overdue,
> and jobs not yet assigned.

**Field side (must work on a phone screen- responsive web)**

> • Login and see today\'s jobs in the order they should be done.
>
> • Open a job and see the site, the contact, and what has to be done.
>
> • Start a job, complete it, or mark it failed with a reason.
>
> • Record the report: notes, at least one photo, and a customer
> signature captured on screen.
>
> • Send location updates while on duty, and stop sending when off duty.

**Interface and experience requirements**

This project is marked on how it feels to use, so these are
requirements, not suggestions.

> • The field side must be usable one-handed on a phone. I will open it
> on a phone during the demonstration.
>
> • Every screen that loads data must handle three states properly:
> loading, empty, and failed. A spinner that never ends, or a blank
> screen on an error, costs marks.
>
> • Every destructive action asks for confirmation. Every save tells the
> user it succeeded.
>
> • Forms validate on the client and report server-side errors against
> the right field.
>
> • A consistent visual language throughout: one set of colours, one
> button style, one way of showing status. Use a component library if
> you wish.
>
> • Readable without strain: sensible contrast, text that is not too
> small, and tap targets big enough for a thumb.

**Required API surface**

> • Authentication returning a token, with roles enforced on the server
> for every request.
>
> • CRUD for users, customers, sites and jobs.
>
> • Assignment, and the job status changes, each validated against the
> state flow.
>
> • Job queries: by staff member and date for the field app; by date
> range and status for the planner.
>
> • Report submission with photo upload and the signature image.
>
> • Location updates in, and a current-positions endpoint out.
>
> • Dashboard figures, computed on the server rather than by downloading
> everything and counting it in Angular.
>
> • All of it through Dapper over MySQL, and documented in Swagger.

**Your specification document must contain**

> • Scope and out-of-scope.
>
> • The data model and the job state diagram.
>
> • A screen list with a one-line purpose for each, and a simple
> wireframe or sketch of the main screens.
>
> • Your answer to the privacy question below.
>
> • What you would build next, with another month.

**Problems I have left for you**

Lighter than Project 2\'s list, as promised --- but these are where the
better marks are.

> • **Privacy.** Tracking people is personal data. Say what you collect,
> who can see it, how long you keep it, and what stops the system
> tracking someone at the weekend. A system that follows staff off duty
> is a system with a problem.
>
> • **Offline.** Field staff lose signal; that is normal, not an edge
> case. At minimum, say what your app does when a submission fails.
> Storing the work and sending it later is worth real credit.
>
> • **Two planners, one job.** Two planners open the same job and assign
> it to two different people. Decide what happens, deliberately, rather
> than finding out during the demonstration.

**Advice for all three groups**

Get something running end to end in the first few days, however small:
one endpoint, one screen, one row in a database, working together.
Groups that build each layer separately and join them at the end usually
discover on 21 December that the layers do not fit.

Commit often and commit individually. A repository with five commits
from one account on the night of the 21st tells me what I need to know
before I read any code --- and under the viva rule it will cost the
other four members dearly.

Write your specification before you build. If you cannot describe the
system in two pages, you are not ready to write it.

When you hit one of the problems I left for you and cannot solve it in
the time, write down what you found, what you tried, and what you would
do with another month. That earns real marks. Pretending the problem
does not exist earns none.

Ask me. A question in week one costs you nothing. A wrong assumption
discovered in week three costs you the project.
