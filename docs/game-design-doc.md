# Airline Manager Game: Design Doc

Running record of design decisions. Updated as we decide things. "Decided" means agreed; "Proposed" means suggested but not yet confirmed; "Open" means still to discuss.

Related docs: `claude/geopolitics-timeline.md` (approved list of world events and their effects); `claude/flying-and-cost-model.md` (aircraft time sharing, operating costs, default fares); `claude/cities-draft.csv` (600-city list) and `claude/aircraft.csv` (109 aircraft types), built by the scripts in `claude/city-data/` and also in the "Airline Game City List" spreadsheet.

Last updated: 2026-12-09

---

## Vision

An airline management game in the spirit of Air Tycoon 3/4. Most mechanics stay similar to AT3/4, with major changes to:
- how demand is generated (real-world affinities: religion, diaspora, tourism, business)
- how tourist destinations work (seasonality, events, realistic surges for places like Mallorca and Split)
- how hubs work
- how aircraft are scheduled (time shared across routes, not one aircraft per route)
- geopolitical awareness (real-world events, wars, travel bans, border changes)

The world should model the real world as closely as practical.

---

## Decided

### Game type and platform
- **Open-ended sandbox** from 1945 to 2030. No win condition.
- **Desktop web browser first.** A standalone desktop program is a later goal.
- **Saving: 3 save slots plus an autosave every turn**, stored in the browser.

### Timeframe and pacing
- Start date: **1945**. End date: **2030**.
- Turn length: **2 weeks**.

### Game setup and start menu
- **The game opens with a start menu** where the player sets:
  - **Airline name**
  - **Livery**
  - **Home base** (any city)
  - **Starting funds** (several options, making the game easier or harder)
- **Name and livery can be changed at any point** during the game, not just at the start.
- **The home base city's country is the airline's nationality.**
- **Loans are available.**
- **Bankruptcy = game over.** If the airline can't make its payments, the game ends.

### Money and inflation
- **All money is in US dollars.** No other currencies.
- **Real US inflation is modelled.** Prices, fares, costs and salaries are shown in the dollars of the year (a 1945 fare looks cheap; a 2025 fare looks expensive).
- Implementation: the game stores everything in fixed "base-year" values and multiplies by the US price index (CPI, roughly 17–18× between 1945 and 2025) when showing or charging money. One table of index values by year.

### World and map
- Real-world geography.
- **600 cities** (list approved 2026-12-09: `claude/cities-draft.csv`).
- Borders and countries change to follow real-world events. Minor border changes that don't affect any city in the game are ignored.
- Wars and geopolitical events happen peripherally (in the background, affecting the player's network) rather than being the focus.

### City draw (attraction)
- **Every city has a draw/attraction score**, based on **population and wealth**, changing over time with real data.
- The draw is split in two:
  - **Outbound draw** (how many people want to fly *out*): mostly population × wealth. Big, rich cities send the most travellers (e.g. London, New York, Tokyo).
  - **Inbound draw** (how many people want to fly *in*): population × wealth as a base, plus boosts for **tourism** (Mallorca, Split, Bali, Cancún), **religion** (Jeddah/Medina, Rome, Jerusalem), **business/finance centres** (London, New York, Frankfurt, Singapore, Hong Kong) and **capitals**.
- **Diaspora links** are pair-specific (Lahore–London) rather than part of a city's general draw.
- **Most travellers make round trips:** everyone who flies out also generates a return trip. So demand on a route is roughly the same in both directions, even when one city is doing most of the "drawing" (e.g. Manchester tourists fly to Mallorca *and back*).
- The city screen shows both scores so the player can see why a city is busy.
- **City scores come from real data:** UN metro population (1950 and 2030 projection) × GDP per person (Maddison Project), compressed, plus judgment points for business, tourism and religion. Airline-built hub traffic (Delta at Atlanta, Qatar at Doha) is deliberately **not** in the city score: in the game it comes from what airlines do.

### Demand
- **Point-to-point (O&D) traffic is the main source of volume.** Connecting traffic is a real but secondary layer: a route like ATL–LGA carries local ATL–LGA passengers plus some connecting passengers (e.g. LGA–DAL via ATL) who chose the player's airline.
- **Connections are simplified:** if both legs exist, passengers can use them. No minimum connection times or timed connection banks.
- Demand layers to model:
  - Base demand (city draw from population and wealth, plus distance)
  - **Religious pull**, e.g. Jeddah/Medina from Muslim-majority countries (Hajj + Umrah)
  - **Diaspora/expat demand** that follows real migration, e.g. Lahore–London
  - **Tourism** with realistic seasonality; resort destinations like Mallorca and Split must reflect their real tourism demand, not just their population
  - **Big events** (e.g. Hajj, World Cup, Olympics) creating temporary spikes
- All of this should follow the real world and change over time (e.g. Mallorca's package-holiday boom, diaspora links growing after migration waves).

### Cargo and mail
- **The game includes cargo and mail revenue** (details proposed below).

### Passenger choice
- Passengers weigh **fare, travel time, number of stops, brand and service quality**. All of these matter.
- **Brand and price matter most.**
- **Four passenger types**, modelled on real-world consumer habits:

| Type | Cares most about | Behaviour |
|---|---|---|
| Price shoppers | Fare | Pick the cheapest option; very sensitive to price changes |
| Brand loyal | Recognized name | Pay a modest premium for an airline they know |
| Quality seekers | Service, aircraft comfort, reliability | Pay more for better service; punish bad maintenance/service and delays |
| Business/time-sensitive | Travel time, fewer stops, frequency | Pay the most; avoid multi-stop routings |

- Each route's demand splits into these types. The mix depends on what kind of route it is (tourism, business, diaspora, religious).

### Cabins and fares
- **Three cabin classes: first, business and economy.** **No premium economy.**
- **Each class has its own fare.**
- **The player sets every fare** on every route.
- **Each route starts with a default fare**, so the player isn't forced to price everything by hand.
- **The route screen shows an indicator of expected market fares** for that route, so the player can see whether their price is high or low.

### Flying model: shared aircraft time
- **Aircraft are not tied to one route.** The player has a pool of aircraft, and each aircraft offers a fixed amount of **flying time** per turn that routes draw on.
- **A route takes as much aircraft time as its schedule needs.** A daily NYC–GRU service might need about 2 long-haul aircraft; a daily ATL–MCO needs only a fraction of one aircraft.
- **The flying model and cost model v1 in `claude/flying-and-cost-model.md` are accepted** as the starting point (2026-12-09), to be tuned in playtesting.

### Aircraft configuration and amenities
- **Aircraft are configured at purchase:** seats per class plus onboard amenities.
- **No refits for now.** An aircraft keeps its purchase configuration for its whole life (may revisit later).
- **Each route also has amenity settings** that boost customer satisfaction.
- **What passengers expect depends on flight time:** a long flight needs much more than a short hop.
- Amenity factors include **legroom, seat quality and in-flight entertainment (IFE)**.
- **Available amenities change by decade** (e.g. IFE technology improves over time).

### Fleet acquisition
- The player can **buy new, buy used, sell, and lease** aircraft.
- There is a **used aircraft market**.
- **Bulk order discounts** for larger new-aircraft orders, as in the real world.
- **Deliveries take time:**
  - **Used purchases and leases are quick.**
  - **New aircraft take time**, and a **large order is delivered gradually over time**, not all at once.
- **Pre-orders:** new aircraft types can be ordered **up to one year before they enter the market**.
- **No wet leasing.**

### Maintenance, breakdowns and safety
- **Aircraft suffer wear and tear.** The rate is affected by the player's **maintenance facilities**.
- **Aircraft sometimes break down.**
- **Aircraft can crash, at roughly real-world rates.**
- **Each aircraft type has its own safety rating** (accident rate).
- **Crash rates follow history:** much higher in the 1940s–50s, falling to only a handful of crashes worldwide per year today.
- **No real-world type groundings** (no Comet/DC-10/737 MAX grounding events).

### Network structure: hubs and focus cities
- The player's network is built around **hubs** and **focus cities**.
- **Both hubs and focus cities support connecting passengers**, but **most connecting traffic flows through hubs**.
- **Every route must start from one of the player's hubs or focus cities.**
- **Exception: long multi-stop routes** (e.g. LAX–MEX–LIM–GRU). The route starts at a hub/focus city, but its later stops and the legs between them don't need to be hubs or focus cities.

### Multi-stop routes
- **Maximum 4 stops** per route.
- **Tickets can be sold on middle legs** (e.g. MEX–LIM on LAX–MEX–LIM–GRU).
- **When seats are limited, passengers flying the whole route (e.g. LAX–GRU) get priority** over middle-leg-only passengers.

### Airports
- **Every airport has a capacity:** a limit on how many flights it can handle.
- **When an airport is full, the player is blocked** from adding flights there until it upgrades.
- **Airports have levels.** Levels **upgrade automatically based on demand**, and each upgrade **takes time** to complete.
- **Upgrades are driven only by in-game traffic.** In phase 1 that means the player's own traffic; once other airlines exist, their traffic counts too.
- **Starting levels in 1945 are based on each airport's real 1945 size** (e.g. London, New York and Paris start large; Dubai starts tiny).
- **Airport level reflects runway length.** It should be fairly realistic but **not a major concern**, except for small regional airports and when larger jets arrive.
- **A few major cities have multiple airports** in the game.
- **When a real airport is replaced** (e.g. Stapleton→DEN, Kai Tak→HKG), the player's operations **move automatically**.

### Travel freedom and geopolitics
- **Travel is relatively free by default**, apart from specific geopolitical restrictions that we program in.
- **The event list in `claude/geopolitics-timeline.md` is approved.**
- **Historical events are always on.** No option to turn history off or swap in random events.
- **Nothing new happens after real history ends.** From the present day to 2030, no invented events; conditions in place at that point continue.
- **Warning:** the player **sees some events coming**, mostly ones that **boost traffic** (Olympics, World Cups, treaties, scheduled openings). **Other events are shocks** with no warning (wars, revolutions, attacks, pandemics, oil shocks, crises).
- **Nationality-specific restrictions** (e.g. Berlin corridors, Soviet bloc access, India–Pakistan bans, Russia 2022) apply based on the airline's nationality.

### Brand
- A **brand/reputation mechanic** that goes up or down based on:
  - advertising
  - maintenance
  - service quality
  - airline size

### Competition
- **Phase 1: player only.** Get the player's airline working before designing competitors.
- Later: competitors, plus the ability to **buy smaller airlines**.

### Aircraft types
- Include **essentially every commercial airliner type with roughly 100+ built** between 1945 and 2030.
- **No separate models for engine options.** One entry per model or major size variant (e.g. 737-800 and 737 MAX 8 are separate; CFM and IAE A320s are not).
- **Aircraft list approved (2026-12-09): 109 types** (`claude/aircraft.csv`), from the DC-3 to the E195-E2.
- **No aircraft that haven't entered service yet** (e.g. 777-9, 737 MAX 10), consistent with "nothing new happens after today".
- **Aircraft purchases follow political blocs** (details proposed below): Soviet-bloc and Chinese types for bloc airlines, Western types for Western airlines, until the Cold War ends.
- **Multiple stops for range are allowed** (technical/fuel stops), so early aircraft can fly long routes.
- **Cabin layout and onboard amenities are set at purchase and can't be changed** (no refits for now).

---

## Proposed (awaiting confirmation)

### Cargo and mail (proposed 2026-12-09)
Real-world grounding: in the 1940s–50s, airmail paid many airlines' bills (often at government-set rates that worked as a subsidy); cargo grew steadily and today belly cargo on widebodies is an important extra income.

**How it works (Beta 1: belly cargo and mail on passenger flights):**
- **Every aircraft type has a cargo capacity** (kg) in its hold, worked out from its size: small for pistons and regional aircraft, large for widebodies. Passengers' bags come first.
- **Mail demand** between two cities grows with their populations and the era: large and well paid in the 1940s–60s (fixed government rates per tonne-km, higher than cargo), shrinking as a share of revenue later (email, couriers). Mail goes on any flight with space.
- **Cargo demand** between two cities grows with their economic size (population × wealth) and trade links, and falls with distance less steeply than passengers.
- **Cargo rates** per tonne-km follow the era (falling in real terms), with no player pricing in Beta 1 (rates are set by the market).
- **Revenue each turn** = mail and cargo carried × distance × rate. Costs: handling per tonne at each end.
- **Route screen shows** passengers, mail and cargo carried and the revenue from each.

**Later (Beta 2+):**
- **Dedicated freighters** (e.g. 747F, 777F, 767F, DC-8F, A300F) and freighter conversions of old passenger aircraft.
- **Combi aircraft** (part passengers, part cargo on the main deck).
- Player-set cargo rates, express/courier traffic, and cargo hubs (e.g. Memphis, Anchorage, Leipzig).

### Aircraft by political bloc (proposed 2026-12-09)
Each airline's bloc comes from its home country, and changes over time:
- **Western bloc** (e.g. US, Western Europe, Japan, Australia): Western types only, until 1991.
- **Soviet bloc** (USSR and Warsaw Pact, Mongolia, Cuba, Vietnam after 1975): Soviet types only, until 1991.
- **China:** Soviet types until about 1970; Western types too from the early 1970s (China bought Tridents and 707s then); Chinese types when they appear.
- **Non-aligned** (e.g. India, Egypt, Yugoslavia, Indonesia, most of Africa): can buy from both.
- **From 1991:** everyone can buy anything, except where sanctions apply (e.g. Iran after 1979, Russia after 2022).

### Flying model details (proposed 2026-12-09)
See `claude/flying-and-cost-model.md`: aircraft groups (type + cabin layout) and a network-wide pool in Beta 1.

### Livery customization (proposed 2026-12-09)
- Pick colours for **fuselage, tail, stripe/cheatline and engines**, from presets or a colour picker.
- Pick a **tail logo** from a set of simple shapes (bird, star, globe, cross, wings, letters) or the airline's initials.
- Choose a **cheatline style** (classic 1950s window stripe, 1970s bold bands, modern swoosh, plain white).
- The livery shows on a side-view aircraft in the menu, and on the player's aircraft icons on the map.
- Changing livery mid-game is cosmetic (no cost), or optionally costs a small "repaint" amount.

### Round trips: timing details (proposed 2026-12-09)
- Most demand is generated as **round trips**: a trip from A to B also creates a return from B to A.
- **Small one-way imbalances** are allowed where they're real:
  - Tourist seasons: more flying *to* resorts at the start of a season, more flying *back* at the end.
  - Hajj: a wave into Jeddah before Hajj, a wave out after it (about one turn later).
  - Events (Olympics, World Cup): in before, out after.
  - Migration (diaspora growth): a small share of trips are one-way.
- In practice: the return half of a trip lands in the same turn for normal trips, and one turn later for events and Hajj.

### Safety model (proposed 2026-12-09)

**Real-world reference points**
- US 1959: about 40 fatal accidents per million departures; under 2 per million ten years later; around 0.1 per million recently (Allianz Commercial).
- Boeing data for the jet fleet: more than 35 fatal accidents per million departures in 1959, under 5 by 1969 (Flight Safety Foundation).
- Worldwide jet fleet 2006–2015: 0.29 fatal accidents and 0.70 hull losses per million departures (Boeing via Flight Safety Foundation).
- Passenger fatality risk roughly halves every decade since the late 1960s: about 1 death per 350,000 boardings in 1968–77 vs 1 per 13.7 million in 2018–22 (MIT study).
- By type, older types are much worse: e.g. 707 about 6.5 and DC-8 about 5.9 hull losses per million departures (older figures quoted on FlyerTalk; to verify). Newer generations (fly-by-wire, from the late 1980s) have the lowest rates (Airbus accident statistics).

**How it works in the game**
- **Chance of an accident per departure** = type's base rate × era factor × aircraft condition × maintenance quality (× possibly a regional factor).
- **Type base rate** comes from the type's safety generation (piston, early turboprop, first-gen jet, second-gen, modern turboprop, glass cockpit, fly-by-wire), listed for every type in `claude/aircraft.csv`.
- **Era factor** falls over time to reflect better air traffic control, navigation, training and regulation, independent of the aircraft.
- **Condition and maintenance** move the odds up or down from there, so a well-maintained airline is measurably safer than a neglected one.
- Rough feel: a 50-aircraft airline in the 1950s might expect an accident every year or two; a 1,000-aircraft airline today might go several years without one.

**Consequences of a crash**
- Aircraft lost (insurance pays part of its value).
- **Big brand hit**, worse if maintenance was poor.
- Temporary drop in demand on that route and for the airline overall.

**Breakdowns (non-fatal)**
- Far more common than crashes: an aircraft goes out of service for a turn or two, causing cancellations and delays.
- Hurts satisfaction and brand; chance rises with age and low condition.

### Maintenance facilities (proposed 2026-12-09)
- **Build maintenance bases** at hubs (and possibly focus cities), with levels.
- Aircraft based at a hub with a good maintenance facility wear more slowly and break down less.
- Without a facility, maintenance is **outsourced**: costs more and is less effective.
- **Maintenance budget slider** per fleet or per aircraft: higher spending = slower wear, fewer breakdowns, lower accident risk, better brand.

### Starting funds and loans (proposed 2026-12-09)
- **Starting-fund presets**, e.g. Easy / Normal / Hard / Very hard, each with a different starting cash amount (and maybe a starting aircraft or two).
- **Loans:** borrowing limit based on the airline's assets and brand; **interest rates follow real US history** (e.g. very high around 1980); repayments each turn.

### Fleet acquisition details (proposed 2026-12-09)

**New orders**
- Each aircraft type has a **production rate** (aircraft per turn) that ramps up after launch, roughly following real production history. Delivery dates come from the production queue.
- **Bulk discount tiers** (to tune), e.g. 1–4 aircraft: list price; 5–9: ~5% off; 10–24: ~10% off; 25+: ~15–20% off.
- **Deposit at order**, rest paid on delivery of each aircraft.
- **Pre-order (launch customer) bonus:** orders placed in the year before a type enters the market get an extra discount and the earliest delivery slots.
- **Cancelling an order** loses the deposit.

**Used market**
- The market is stocked by a simulated world fleet: aircraft age out of other (off-screen) airlines and appear for sale, based on how many of each type were built and when.
- **1945 special case:** a flood of cheap war-surplus aircraft (C-47/DC-3, C-46, C-54/DC-4) right at the start, as happened historically.
- Used aircraft come with an **age and condition**, and an **existing cabin configuration** (since there are no refits).
- **Price** depends on age, condition and how in-demand the type still is.

**Selling**
- Sell price depends on age, condition, maintenance history and current demand for the type. Selling is quick.

**Leasing**
- **Quick delivery**, low upfront cost, **lease payment every turn**.
- **Lease term** (e.g. 2–10 years); returning early costs a penalty.
- Leased aircraft come in the lessor's configuration (or a choice of standard configurations).

**Aircraft condition**
- Condition drops with use and age; maintenance slows the drop.
- Condition affects reliability (breakdowns and delays), safety, passenger satisfaction, brand and resale value.

### Fare indicator (proposed 2026-12-09)
On each route, per class:
- **Expected market fare range** (e.g. "typical economy fare: $180–$240"), based on distance, era, route type and demand.
- **Where the player's fare sits** in that range (cheap / typical / premium).
- **Estimated passengers at the current fare**, so the player sees the tradeoff before ending the turn.
- Default fare = middle of the typical range (formula in `claude/flying-and-cost-model.md`).

### Aircraft vs route amenities (proposed 2026-12-09)
Split amenities by what physically lives on the plane vs what is a service choice:

**On the aircraft (set at purchase, permanent):**
- Seats per class and **seat pitch (legroom)**. More legroom = fewer seats.
- **Seat type** per class, unlocking over time, e.g.: standard seat → recliner → sleeper/angled seat → lie-flat bed → suites.
- **IFE hardware**, unlocking over time (dates approximate, to verify):
  - 1940s–50s: none (windows, magazines)
  - 1960s: projected movies and audio headsets
  - 1980s: overhead screens
  - 1990s: personal seatback screens
  - 2000s: on-demand seatback entertainment
  - 2010s: Wi-Fi, then streaming to personal devices
- Possibly: galley size (limits meal service), lavatories.

**On the route (changeable any time):**
- Meal service level per class (none / snack / hot meal / multi-course).
- Drinks (incl. complimentary alcohol), amenity kits, blankets/pillows.
- Possibly: lounge access at hubs for premium passengers.

**Satisfaction vs flight length:**
- Each amenity's value depends on flight time. Example: a lie-flat bed matters hugely on a 12-hour overnight flight and barely at all on a 1-hour hop; no meal is fine on short flights but hurts satisfaction on long ones.
- Expectations rise over time: what impressed passengers in 1960 is below standard by 2000. With no refits, older aircraft slowly lose appeal, which encourages fleet renewal.

**Class availability over time (to verify):**
- First class and a single economy/tourist cabin early on; business class appears around the late 1970s.

### Passenger mix changing over time (proposed 2026-12-09)
Cheap to build: a small table of mixes at a few anchor years, and the game blends smoothly between them. Then each route type shifts its mix up or down from that baseline.

Real-world grounding:
- Before the pandemic, business travellers were roughly 12% of passengers but a far bigger share of revenue and profit (sources: Fortune, Business Travel News Europe, McKinsey via Fox Business).
- In surveys, price is the top factor in choosing an airline, followed by schedule and comfort; brand loyalty by itself ranks lower (IATA 2016 Global Passenger Survey; ICLP survey).
- Historical: before deregulation (US 1978, Europe 1990s) fares were regulated and flying was expensive, so early travellers were mostly business and wealthy. Price shoppers grow sharply with charter/package holidays (1960s+), deregulation and low-cost carriers (1990s+). Premium leisure grows again in the 2020s.

Draft baseline mix (whole-network average, to tune in playtesting):

| Year | Price shoppers | Brand loyal | Quality seekers | Business |
|---|---|---|---|---|
| 1945 | 10% | 20% | 30% | 40% |
| 1965 | 25% | 20% | 25% | 30% |
| 1985 | 35% | 20% | 20% | 25% |
| 2005 | 50% | 18% | 17% | 15% |
| 2030 | 48% | 18% | 22% | 12% |

Route type adjustments (examples):
- Tourism (Manchester–Mallorca): many more price shoppers, very few business.
- Business (New York–Chicago): more business and brand loyal.
- Diaspora and religious (Lahore–London, Hajj): mostly price shoppers, with some brand loyalty to familiar airlines.

### Phase 1 competition stand-in (proposed 2026-12-09)
With no rival airlines yet, the player still needs something to win passengers from. Proposal:
- **Price affects how many people fly at all** (high fares shrink total demand, low fares grow it).
- **An abstract "rest of the market"** (other airlines, plus trains, ships and cars in the early decades) takes the share the player doesn't win. Brand, service, travel time and stops decide the player's share.

### Hub vs focus city (proposed 2026-12-09)
Based on how real airlines use them:

| | Hub | Focus city |
|---|---|---|
| Cost | High setup fee + ongoing upkeep | Lower setup fee + upkeep |
| Connecting passengers | Yes: the main connecting points | Yes, but far fewer |
| Crew/maintenance base | Yes: cheaper operating costs on routes touching it | Yes, smaller discount |
| Local brand boost | Strong: bigger share of local demand (loyalty, corporate contracts) | Moderate |
| Airport capacity share | Priority for flights/slots | Normal |
| Fare power | Some pricing power when dominant ("fortress hub") | None |
| Limit | Few; maybe tied to airline size/brand | More allowed |

Possible extras:
- A focus city can be upgraded to a hub once the player has enough flights there.
- De-hubbing (closing a hub) is possible, but loses the local brand boost.

### Multi-airport cities (proposed list, to confirm)
- New York: LGA, Idlewild/JFK (1948), EWR
- London: Northolt/Croydon→LHR, LGW, STN (later)
- Paris: Le Bourget→ORY, CDG (1974)
- Tokyo: HND, NRT (1978)
- Chicago: MDW, ORD
- Washington: DCA, IAD (1962), BWI
- Moscow: VKO, SVO, DME
- Milan: LIN, MXP
- Possibly: Los Angeles area (LAX, BUR, LGB, ONT), San Francisco Bay (SFO, OAK, SJC), Rome (CIA→FCO), Berlin (Tempelhof/Tegel/Schönefeld→BER), Osaka (ITM, KIX 1994), Bangkok (DMK, BKK 2006), Shanghai (SHA, PVG 1999), Istanbul (IST, SAW)

---

## Beta 1 status (built 2026-12-09)

Playable at the "Airline Manager Beta 1" artifact. Source in `claude/game/` (index.html, ui.js, engine.js, world.js); data files are generated from `claude/cities-draft.csv` and `claude/aircraft.csv` (with tourism boom years added per city).

**In Beta 1:** start menu (name, livery editor, home base, starting funds), world map (aeronautical-chart style, zoom and pan), 600 cities, all 109 aircraft types with bloc rules, buy used (war surplus at the start), order new (bulk discounts, deposits, gradual deliveries, pre-orders), lease, sell, shared aircraft time, hubs and focus cities, routes from hubs, fares per class with fare indicator, fuel stops for range, demand model (city draw, separate tourism layer with boom years and seasons, Hajj, diaspora, events, Cold War rules, bans), passenger types and market share against incumbents, connecting passengers through hubs and focus cities, belly cargo and mail, full cost model, loans and bankruptcy, inflation, brand, airport levels with traffic-driven upgrades, all approved world events to 2026, news feed, 3 save slots plus autosave.

**Not yet (Beta 2):** amenities and service levels, maintenance bases, breakdowns and crashes, selling tickets on middle legs of multi-stop routes, airspace detours, dedicated freighters, used-aircraft condition, competitors.

**First playtest checks (tuning):** early-game difficulty and profit margins (a few full DC-3 routes are quite profitable once brand rises), how fast brand grows, connecting-passenger volumes at big hubs, the size of tourism flows, mail revenue in the 1940s–50s.

## Beta 2 changes (built 2026-12-09, after Luke's first playtest)

Luke's feedback on Beta 1: fractional aircraft ("1.4 in use") is wrong; range didn't matter; ads and maintenance need sliders with visible effects; too easy (solid profit after one turn); more starting cash; banks with visible caps, not open-ended loans; airline stats and yearly line graphs; realistic aircraft pictures; delivery rate should depend on order size; remove the bloc note; weekly and holiday demand; a 7-day schedule per route. UI to be iterated later.

- **Whole aircraft, individual schedules.** Each aircraft is a named ship with its own weekly hours (util × 7, max ~1.7 × daily util in one day). Round trips are packed onto individual aircraft automatically. An aircraft is based where its first route starts and only flies routes from that city, so one aircraft can fly several short routes from a hub, and a long daily route can need 2+. "In use" is a whole number. Saving a route that needs more aircraft than are free is refused with the number needed.
- **7-day schedule.** Each aircraft type on a route has round trips per day, Monday to Sunday (quick buttons: daily, weekdays, Fri–Sun). Demand differs by day: business peaks Monday and Friday, leisure Friday to Sunday. Passengers who can't get a seat: 30% try the next day.
- **Holiday calendar.** Christmas–New Year, Easter, US Thanksgiving, US spring break, northern and southern summer, Chinese New Year (lunar, reduced on the mainland before 1980), Diwali, Eid al-Fitr and al-Adha, Japan's Golden Week (from 1955). Each raises leisure and cuts business travel for the cities that keep it; averaged over the turn's 14 days.
- **Range enforced.** No leg may be longer than the aircraft's range. Routes have explicit fuel stop cities (up to 4), with a "Suggest stops" helper. Stops add ground time and fees and reduce share against nonstops. Passengers only travel end to end (selling middle legs is still later).
- **New routes ramp up**: 35% of eventual demand at opening, full after 13 turns (~6 months). New stations cost a one-off opening fee.
- **Harder**: brand starts at 10 and moves 3% of the gap to its target per turn; stronger 1940s–60s competitors; condition affects comfort and value.
- **Starting funds** (2025 dollars): easy $80M, normal $40M, hard $20M, very hard $10M.
- **Banks**: four fictional lenders with visible caps. Atlas Commercial (prime +1.5%, 5 yrs, needs six months' trading and a profit), Meridian Aircraft Finance (prime +1%, 12 yrs, up to 70% of owned aircraft value), Harbour & Co. (prime +4%, 3 yrs, lends to anyone), Crown Trust (prime +2.2%, 8 yrs, needs brand 35+). Fixed-rate loans in that year's dollars, repaid in equal payments every turn; pay off early anytime. Bankrupt if cash is still negative at the end of the turn after a warning.
- **Advertising slider** 0–10 showing spend per turn and brand points; **maintenance slider** 50–150% showing cost, condition change per turn and brand points. Maintenance cost now rises with spending (Beta 1 had it backwards). Brand target = base 5 + advertising + network size + service + reliability.
- **Deliveries** follow the factory: a backlog before the first delivery (longer for new and popular types, short near end of production), then a share of monthly production that grows with order size. The order screen shows first and last delivery dates.
- **Aircraft pictures**: side views of all 109 types drawn from real length, fuselage height, engine layout, wing position, tail type and nose, in the player's livery, on the start screen (with a model picker), in fleet, order and lease screens, and the Airline tab.
- **Airline tab**: passengers last turn, year to date and last year; profit and revenue to date; brand meter with label (Unknown → Iconic) and its parts; line charts of profit and passengers by year with year to date.
- Bloc note removed from the aircraft lists (bloc rules still apply).
- Old Beta 1 saves are converted when loaded.

## Open: needed before a beta build

### Still to decide
1. **Beta scope:** confirm the proposal below (cargo and mail now included).
2. **Cargo and mail:** confirm the proposal above (belly cargo and mail in Beta 1; freighters later).
3. **Aircraft by bloc:** confirm the bloc rules above.

### Can use defaults in beta (tune later)
- Confirm the other proposals above (passenger mix, competition stand-in, safety, maintenance, fleet details, fare indicator, amenities, hub vs focus, multi-airport list, livery, aircraft groups).
- How each extra stop affects demand and fares.
- Already-scheduled events after today (2028 LA Olympics, 2030 World Cup, Hajj).
- Nationality when the home city changes country (proposed: follows the home city).
- Curfews and special airport rules (e.g. DCA perimeter rule).

### Proposed beta scope (proposed 2026-12-09)
**Beta 1 (first playable):**
- Start menu (name, livery, home base, starting funds), editable later.
- World map with the 600 cities.
- Buy and lease aircraft (types from 1945–1970), new and used, following bloc rules.
- Hubs and focus cities; open routes; set fares per class; schedule flights per week using shared aircraft time.
- Demand model: city draw, distance, round trips, passenger types, tourism seasonality, Hajj.
- Belly cargo and mail on passenger flights.
- Two-week turns: passengers, cargo, mail, revenue, costs (cost model v1), cash, loans, bankruptcy.
- Brand (basic: advertising, service, size).
- Geopolitical events 1945–1970 and inflation.
- Save/load: 3 slots + autosave.

**Beta 2:** full aircraft list to 2026, amenities and cabin details, maintenance bases, breakdowns and crashes, used-market depth, multi-stop routes, airport upgrades, dedicated freighters, events to the present.

**Later:** competitors, buying airlines, refits, standalone desktop program.

### Later phases
- Competitor design.
- Buying smaller airlines.
- Refits (possible later addition).
- Standalone desktop program.

## Beta 3 changes (built 2026-12-09, after Luke's second playtest)

Luke's feedback on Beta 2: a schedule shouldn't allow flights a plane can't physically make; used planes too young and cheap to run; advertising raised brand too fast; drop bar graphs and hand-holding text; better finance breakdown; sortable routes; know where every aircraft is hour by hour; paying on delivery made cash confusing; recognition should take years and routes months to years; religious draw belongs in tourism; expansion should cost realistically; domestic and small-city demand should beat foreign; much better aircraft drawings; a globe with rivers, lakes, colour and borders; fleet tab by type with ships in a drop-down; allowed to go cash-negative for a while before bankruptcy.

**Decided in this round:** auto rotations (Luke chose this over manual per-aircraft scheduling); pre-delivery payments, with a discount for paying cash in full; bulk discounts on a smooth scale starting at 10 aircraft.

- **Hourly schedules.** Each flight has a local departure time and the days it operates. The aircraft flies out, turns round at the destination (type's turnaround time) and flies back; it is always at a known place. Flights are assigned automatically to individual aircraft of that type; an aircraft only takes a flight if it's back at base and turned round in time, so impossible schedules are refused with the number of extra aircraft needed. Each aircraft's week shows as an hour-by-hour timeline in its base's local time. No fixed weekly hour limit any more.
- **Time zones** (standard time, no daylight saving) for every city; departure and arrival times are shown local.
- **Departure times matter for demand**: business travellers want early morning and early evening; everyone avoids the middle of the night (long-haul red-eyes are fine); late-night arrivals put people off on short flights.
- **Both directions** are calculated separately, day by day.
- **Used aircraft** are mostly 6+ years old (war surplus excepted) with lower condition. Maintenance rises steeply with age (×1.5 at 15 years, ×2.4 at 25) and every aircraft costs upkeep even when parked.
- **Brand**: starts at 3, rises about 1.2% of the gap per turn (years to build), falls faster (3%). Advertising is weaker and scales with how big the network is. New "reputation over time" part.
- **Route ramp-up**: 30% of eventual demand at opening, about 63% after 7 months, near full after 18 months.
- **Religious draw is part of the tourism (visitor) layer**; Hajj timing still applies.
- **Domestic boost**: domestic pairs ×1.2, rising to ×1.9 for small cities; foreign pairs 0.25 (1945) to 0.7 (2010+).
- **Costs that grow with expansion**: one-off station opening fee per new city (×1.8 abroad), station costs per city and per departure (×1.5 abroad), hubs and focus cities with running costs, head office costs rising faster than fleet and network size, overhead % of revenue, depreciation on owned aircraft. Testing: a 1946 DC-3 start loses ~34% in year one, ~+5% in year two, ~+13% in year three. Leasing six 727s at once in 1975 on normal funds goes bankrupt.
- **Paying for new aircraft**: 10% deposit at order, then equal payments every turn until each aircraft arrives (nothing due on delivery); or pay in full at order for 4% off. Bulk discount 0% below 10 aircraft, 4% at 10, ~8% at 20, ~14% at 50, 20% at 100, up to 30%. Leases take a two-payment security deposit, refunded at the end.
- **Bankruptcy**: cash may go negative (overdraft at prime + 7%). Bankrupt after 10 turns in a row overdrawn and losing money (warnings from turn 7), or immediately if the overdraft passes a floor set by owned aircraft and revenue.
- **Globe**: rotatable, zoomable 3D globe with historical borders (1945, 1960, 1994, 2010 maps; empires share a colour), rivers, lakes and graticule.
- **Aircraft drawings rebuilt**: every type drawn from real length and fuselage height, with wing sweep and dihedral, correctly sized nacelles (low and high bypass), pylons, propellers with spinners and blades, landing gear and bogies, doors, exits, windscreens, dorsal fins, T-tails, winglets, sharklets, raked tips, 747 hump, A380 double deck, tail-dragger stance.
- **Interface**: routes table sortable by name, distance, flights, passengers, load and profit; route screen shows a week table (flights, seats, demand, passengers flown) for each direction instead of bars, without explanatory text; finance shows income and expenses for last turn, this year and last year with an expense donut and list, plus cash flow; fleet tab is by aircraft type with full specs, individual aircraft in a drop-down with their timeline.

**Known rough spots:** the Constellation, DC-10 tail engine and 747 hump drawings are weaker than the rest; historical border maps are snapshots (1960 map used until 1991).

## Beta 4 backlog (Luke's feedback on Beta 3, 2026-12-09; to build after the rival-airline design is settled)

**Map**
- Much more detailed borders that change through the years (more snapshots than 1945/1960/1994/2010), plus country names on the map.
- Remove the map legend.

**Turn report**
- A popup every turn: last turn's finances, passengers compared with the turn before and with normal (e.g. same turn last year / recent average), and the news.

**Fleet**
- Fleet becomes a large popup window so it isn't cluttered.
- Show only the seats each of my aircraft actually has, not typical or maximum.

**Employees and company**
- A section to manage employees and company activities: pay levels and other levers (to design: e.g. pilots, cabin crew, mechanics, ground staff, office; pay vs market rate affects morale, service, strikes and hiring; training; unions by country and era).

**Finance**
- Aircraft payments and other cash-flow items included in the charts. Two pie charts: income and expenses. Plus a full finance sheet (income statement, balance sheet, cash flow).

**Routes and scheduling**
- Bug: load factor in the routes list differs from what the route screen shows.
- Route screen shows which aircraft fly it; with a bigger screen, show the schedule there too.
- Adding multiple flights a day with the same aircraft is unintuitive.
- Scheduling becomes a big popout: pick an aircraft with free time, see which hours it (and the airport) has available for the new route, and place flights in free slots visually.
- Passenger demand must respond more strongly to departure times now that hours matter.

**Airports**
- Airports should feel like places you deal with: real slot/gate limits by hour, so all flights can't leave at 08:00; peak-hour congestion; airport fees and facilities.

**Cities and hubs**
- Selecting a city opens its own menu with a relevant breakdown. For a city you don't serve: an option to open an office/station, with its cost.
- Hubs get their own menus: amenities (lounges, maintenance base, terminal space, ground handling, catering…) and other hub matters.
- Remove "(incl. pilgrims)".

**Aircraft drawings**
- Still not good enough. Base each drawing on what the real aircraft looks like; types must look different from each other.

**Units**
- All units in US customary: miles (statute or nautical for flying), feet, pounds, gallons, mph/knots.

## Rival airlines (decided 2026-12-09)

- **Rivals replace the abstract competitor.** Passengers choose between all airlines actually flying a route; a small residual share stays for rail, sea and unsimulated airlines.
- **Fully simulated.** Real airlines start at their real founding dates and bases with roughly realistic starting fleets and capital, then live or die by the simulation. No scripted collapses or mergers.
- **Mix of rivals:**
  - Real airlines: flag carriers and big domestic airlines, appearing when they really did (e.g. Pan Am, TWA, American, United, Eastern, Delta, KLM, BOAC, Air France, Swissair, Sabena, Aeroflot, Qantas, Trans-Canada, Iberia and Varig from 1945; BEA, SAS, Alitalia, Aer Lingus, Cathay Pacific, Air India International, El Al, Lufthansa (1955), JAL, Southwest, Emirates, Qatar and others later).
  - Random startups with generated names, random starting money and a strategy. Founding waves follow history: US deregulation (1978), the EU single market (1997) and Asian low-cost carriers (2000s). Most stay small or fail; a few succeed.
  - A few multi-country low-cost carriers, mostly European (Ryanair, easyJet and Wizz at their real dates, plus random ones), basing aircraft in several countries.
- **Numbers:** about 50 rivals in 1945, at most 150 active at once.
- **Same rules as the player:** demand, costs, aircraft prices and delivery queues, bloc and sanction limits, airport capacity, bankruptcy. Flag carriers get some state support (bailouts) before they can die.
- **Good, not perfect:** each rival reviews its network every few turns. Personalities: flag carrier, legacy hub airline, low-cost carrier, leisure, regional. Reactions are delayed, demand estimates are imperfect, and some over-expand. They respond to the player: fare matching, adding flights, competing for slots and peak hours.
- **No regulation** for now: no route licences, traffic rights or fare controls.
- **Names:** real airline names and bases with simple generated liveries, no real logos. Luke will add his own art and logos later.
- **Interface:**
  - Map modes showing a chosen rival's network, or all rivals'.
  - An "Airlines" menu listing every airline. Selecting one gives a limited view like the player's own airline page: home, hubs, fleet by type, routes, brand, passengers, rough financial health. No full books.
  - Route screens show who else flies the route, with their flights and fares.
  - News: launches, bankruptcies, mergers, new routes into the player's hubs.
- **Buying and selling airlines (realistic):**
  - Cash-poor, loss-making or bankrupt airlines can be bought. Healthy airlines aren't for sale.
  - Price is based on the value of aircraft, other assets, network, slots and brand, minus debts, with a discount for distress. The buyer takes on the debts.
  - Bankrupt airlines' assets (aircraft, slots, hubs) go to the used market or to a buyer.
  - Rivals buy and merge with each other too.
  - After buying, the player chooses to merge it into their airline (fleet, routes and hubs move over; one-off integration costs; brands blend) or run it as a subsidiary with its own name.
  - The player can also sell a subsidiary, or the parts of one.

## Art pipeline (planned)

Luke will supply his own aircraft art and logos. The game will take drop-in images per aircraft type (side view, ideally SVG or transparent PNG, with separate layers or masks for livery colours) and per airline logo, falling back to the generated drawings where no art exists.

## Beta 4 changes (built 2026-12-09)

Everything from the Beta 4 backlog and the rival-airline decisions, except where noted.

**Rival airlines**
- About 50 real airlines are flying on Jan 1 1945. Around 90 more real ones appear in the year they were founded, through to flydubai in 2009.
- Random startups appear at realistic rates for each era: a US wave after 1978 deregulation, Europe 1997–2012 and Asia 2001–16. None appear in the Soviet bloc or China before 1991.
- Startup money is random, typically around $8M (2025 dollars), ranging from $1.5M to $80M. There is a cap of 150 active airlines.
- There are five kinds of airline: national, network, regional, low-cost and holiday. Each has its own fares, pay, advertising, maintenance and catering habits.
- Ryanair, easyJet, Wizz and Norwegian set up bases across Europe, and AirAsia does the same across Southeast Asia.
- Every airline is a full simulation running on the same rules as the player: same costs, same banks, same bankruptcy. Each one reviews its network every few months. It closes losing routes, adds frequency where planes are full, sets fares by load factor, buys, leases or retires aircraft, borrows, sets pay, and opens second hubs.
- National airlines get government support until about 1990: losses are partly covered, up to 3 times. Private airlines simply fail.
- **Buying airlines:** any airline that is losing money, overdrawn or bankrupt can be bought, by you or by a rival. National airlines can only be bought once they are bankrupt, or after privatisation starts in 1987. You can merge the airline in or keep it as a subsidiary, and a subsidiary can later be merged or sold. A bankrupt airline is listed for sale for 8 turns, then broken up, and its aircraft go onto the used market.
- **Airlines menu:** a sortable list of all airlines. Selecting one shows a limited view: fleet, routes, hubs, passengers, brand, a revenue band and its financial health, with a "Show on globe" button.
- **Map modes:** My network, All airlines, or any single airline.

**Map**
- Borders come from CShapes 2.0 and are redrawn whenever they change. Examples: Indian partition, decolonisation, German reunification, the Soviet breakup, Yugoslavia.
- Country names are shown on the map, and the legend has been removed.

**Turn report pop-up** (shown after every turn): revenue, expenses and profit, cash change, and load factor. Passengers are compared with the turn before, the last-6-months normal and the same time last year. It also shows where the money went and that turn's news.

**Fleet** is now a large pop-up with tabs: My fleet, Buy used, Order new, Lease and On order. My fleet shows each type you own with your actual cabin layouts, specs, condition and age. Pick a single aircraft to see its weekly timetable, rename it or sell it.

**Company tab**
- Pay for pilots, cabin crew, mechanics, ground staff and office staff, shown against the market rate.
- Pay drives morale. Morale drives service and reliability, and in union-heavy eras low morale causes strikes that cancel flights.
- Also on this tab: a training budget, frequent flyer program (1981+), catering level, sponsorship, and your subsidiaries.

**Finance**
- Money-in and money-out donut charts include cash-flow items such as aircraft payments, deposits, loans, new offices and hubs.
- Income statement, cash flow, and a balance sheet.
- Each view covers last turn, this year so far, or last year.

**Routes and scheduling**
- The route window is a large pop-up. Fares, stops, competition, last turn's actual results and the schedule estimate are on the left, and the scheduler is on the right.
- **Scheduler:** pick an aircraft (each shows its hours already flying), pick days, then click the week timeline to place a round trip. The timeline shows that aircraft's whole week across all routes. Heat strips show which departure hours passengers like and how many slots are free at the airport.
- Every flight belongs to one specific aircraft, so there can be no double-booking.
- Passengers now care much more about departure time: red-eyes and very early flights sell badly.
- **Load factor fix:** the routes list and the route window now both show last turn's actual results. The estimate is labelled as an estimate.
- Connecting passengers can no longer overfill a flight. This was a bug that pushed load factors above 100%.

**Airports**
- Each airport has a level, a runway length and a limit on departures per hour, shared by all airlines.
- Busy airports upgrade over time when peak hours stay above 70% full.
- An "Own gates" facility gives you 3 extra departures an hour.

**Cities and hubs**
- Clicking a city opens its own menu. It shows country and bloc, time zone, demand, business and tourism draw, airport level and free slots by hour, which airlines are there, and the biggest travel markets.
- If you have no office in a city, the menu offers one and shows its cost. Opening an office abroad costs more.
- The hub menu has facilities (lounge, maintenance base, catering kitchen, own gates, own ground handling), your departures by hour, its routes and the aircraft based there.

**Other changes**
- "(incl. pilgrims)" has been removed. All units are US: miles, mph, feet, lb, US gallons.
- Old saves are converted automatically.

**Art:** the game now reads `data/art.json` if it exists, which holds one SVG per aircraft type. Livery colours go in through the `{{fuselage}}`, `{{tail}}`, `{{stripe}}`, `{{engine}}` and `{{name}}` placeholders. Any type with no art falls back to the generated drawing. The generated drawings were not redrawn this beta, since Luke's own art will replace them.

**Balance notes** (from a 30-year test with a simple bot player):
- Incumbents earn margins of about 10–20% through the 1950s and 60s. The early-70s fuel shock and widebody overcapacity push the big carriers into losses, as happened in reality.
- The airline count settles at about 65–78 active.
- Speed is about 80 ms a turn in 1945 and about 650 ms a turn by 1974. This may need optimising later.

## Beta 5 changes (built 2026-12-10, after Luke's Beta 4 playthrough)

Luke's notes on Beta 4:
- Replacing old aircraft should be easy.
- Rival airlines fail a bit too often, though the state bailouts are good.
- Everything financial belongs under Finance.
- Rename the tabs to "My airline" and "Other airlines".
- Menus should stay hidden until opened, so the globe is most of the game.
- Pop-ups should move and resize.
- Airport levels are too restrictive: DC-8s were landing in Mumbai by 1970.
- Add about 100 busy airports, especially in the US, Russia and China (China already had plenty), and cut low-traffic cities.
- Load factors looked wrong: a route showing 19% load was making money.
- Demand by 1971 felt too low.
- Buy used aircraft by type first, then pick an airframe and see its seller.
- Buy new aircraft by manufacturer first, then model.

Luke's choices: about 700 cities; menus in a side drawer; pop-ups movable and resizable.

**Load factor and demand**
- The bug: the route window's estimate left out passengers connecting through your hubs, while the actual results counted them, so the window showed 19% while the aircraft really flew about 50–70% full. Estimates now include connecting passengers, using last turn as a guide, and show local and connecting separately.
- Connecting traffic was too generous:
  - Each city pair through a hub could use half of a flight's empty seats, without reducing what was left for the next pair. Spare seats are now shared across all pairs.
  - A nonstop by any airline on the same city pair now cuts the number of people willing to connect.
  - Connecting passengers can never overfill a flight.
- Demand grows much faster over time. US domestic demand now grows about 14× from 1946 to 1971, in line with the real growth in airline passengers; before it was about 5×. It grows about 3.7× more by 2030.
- The share of passengers lost to modes outside the game (rail, ships and unmodelled airlines) now shrinks further once airlines offer enough seats. The minimum dropped from 45% to 22%.
- Travellers favour their own country's airline, by about 25–70% depending on passenger type. This applies to every airline, including yours, on routes touching its home country.
- About a quarter of every fare now follows the fuel price, so fares rise after the oil shocks as they did in reality.

**Airports**
- Runways now lengthen through the jet age, capped at each airport's real runway length today. Big airports get longer runways first and small ones lag behind. Mumbai can take a DC-8 from the early 1960s.
- The city menu shows each airport's actual runway length.
- More departures per hour at each airport level: 4, 8, 14, 24 and 40, up from 2, 4, 8, 16 and 32.
- Airports upgrade sooner: when the busiest hours are 60% full (was 70%), taking about 5 months (was 6).
- The A380 needs a level-4 airport (was level 5).

**Cities**
- 702 cities, up from 600.
- **147 added**, mostly busy real airports:
  - 29 in the US, including San Jose, Reno, Savannah, Boise and Northwest Arkansas.
  - 21 in Russia, including Rostov, Krasnodar, Irkutsk, Khabarovsk, Murmansk and Kamchatka.
  - 8 more in China.
  - Others in Canada, Mexico, Europe, India, Southeast Asia, Latin America, Africa and Oceania.
- **45 cut**: small capitals and minor resorts with little real traffic, such as Bangui, Maseru, Banjul and Boracay. Fuel-stop airports and every city used by world events or rival airlines were kept.
- Coordinates fixed for Tripoli (it had been drawn at 0°, 0°), Siem Reap and Nicosia.
- Old saves are cleaned automatically: routes, offices and hubs in removed cities are dropped.

**Rival airlines**
- Real airlines start with about 1.8× the money, and startups about 1.6×.
- A failing private airline can go back to its investors before going bust: real airlines up to twice, startups once and less reliably.
- Before deregulation (US 1978, Europe 1997, other countries at their own dates):
  - A failing private airline is usually merged into a healthy airline from its own country, as Capital merged into United in 1961.
  - State-owned flag carriers keep getting rescued until 1990. After 1990 they get at most three rescues.
  - Rival airlines don't start fare wars (fares stay above 90% of the market fare).
  - None of this restricts the player.
- Smarter AI:
  - New routes are sized to account for airlines already flying them.
  - Thin markets get the smallest aircraft, flown only a few days a week.
  - Airlines with fewer than 3 routes always find a route to open.
  - Routes that politics has suspended get closed.
  - Small airlines keep growing while their aircraft are full.
  - Only airlines with 10 or more aircraft cut routes when they lose money.
  - Cash-rich airlines order modern aircraft, and the new aircraft take over the oldest aircraft's schedules, which are then sold.
  - Advertising scales with airline size and local wages (tiny airlines were spending half their revenue on ads).
- **Result (40-year test):**
  - Typical margins of 6–14% through the 1950s–60s, dipping below zero in the 1974 oil shock.
  - No real airline collapses before deregulation; weak ones merge (32 mergers by 1974).
  - Some startups fail.
  - After deregulation airlines can fail outright again.

**Fleet**
- **Replace:** pick one of your aircraft in My fleet, choose an unused aircraft, and it takes over every flight at the same times. You can sell or return the old one in the same step. If the new aircraft is slower and the times would overlap, you're told to move a flight first. Rival airlines use the same action to renew their fleets.
- **Buy used:** a list of aircraft types for sale with counts and price ranges. Pick a type to see each airframe: seller, year built, condition, cabin, upkeep and price.
  - Sellers are named: other airlines retiring aircraft, liquidators of bankrupt airlines, aircraft brokers, and government war-surplus boards until the early 1950s.
- **Order new and Lease:** pick a manufacturer first, then a model.

**Interface**
- The globe fills the screen.
- The menus (My airline, Routes, Fleet, Finance, Company, Other airlines, News) sit in a rail on the right edge. Clicking one opens a drawer over the globe; clicking it again, or ✕, closes it. All menus start closed.
- "Overview" is merged into **My airline**: passengers, load factor, brand, hubs and offices, other airlines at your home, livery and saves.
- **Finance** now holds all the money: cash, loans and net worth; profit last turn, this year and last year; profit per turn and by year; money in and money out; income statement, cash flow and balance sheet; banks, advertising and maintenance.
- Pop-ups float over the globe. Drag a pop-up by its title bar and resize it from the corner. Each kind of pop-up remembers its own size and position.

**Speed:** trips, route legs and aircraft lookups are cached, and duplicate airport-slot counts are skipped. A turn now takes about 0.07 seconds in 1945, 0.3 seconds in the mid-1960s and 0.6 seconds by the mid-1970s, with the busier skies. The late game will need more work.

## Beta 6 changes

- **Timetables.** A route is now a list of departures. Each one has a time out, a time back ("as soon as ready" or a set local time at the far end), the days it runs, and a pool of aircraft. Each day's flight goes to the first aircraft in the pool that is free, so three planes can share one daily LAX–LHR service. If no aircraft can cover a day, saving fails and names the day and the reason.
- **Same pair, different stops.** A nonstop and a stopover service between the same two cities can be separate routes. Only identical stop lists count as duplicates.
- **Fare tool.** On the Routes list you pick a load range (from–to %) and set every matching route's fares to a % of market. Fares are listed as a % of market.
- **Filters by hub.** The Routes list filters by hub, the Fleet window filters by base, and the map has a "My routes from one hub" mode that dims all other routes.
- **Fleet.** The Fleet window shows totals (owned / leased / not flying / on order). The Routes list has an aircraft column.
- **Cabins.** Each aircraft type remembers your last layout. New and leased aircraft get legroom (Tight / Standard / Roomy, which changes capacity), premium seat type (Standard → Sleeperette 1950 → Angled 1985 → Lie-flat 1998 → Suite 2007) and entertainment (None → Music 1950 → … → On-demand + Wi-Fi 2010). These cost money per seat, raise comfort for comfort-minded and business travellers (more so on long flights), and judge each era against that era's own standard.
- **On board, per route.** Food, drinks and comfort extras are set per route, with names that change by decade. What passengers expect depends on flight length and era: generous in the regulated years, and after 2002 short flights expect less. Offering less than expected costs demand, and more gains it. Each level adds cost per passenger.
- **Leases.** You get warnings 26 and 6 turns before a lease ends. On the return date the aircraft gets one turn's grace, and the turn report offers to extend it by +1 / +2 / +5 years (at 92% of a new lease rate) or return it now. Extending is also available from the ship details.
- **Cities and standings.** The city menu lists your routes there; click one to open it. Other airlines starts with your rank among all airlines on 11 measures.
- **Demand score 0–300.** Displayed scores are three times the old scale. The engine result is unchanged.
- **Cities: 790.** 88 new: 32 US, 10 Brazil, 8 Germany, 10 Middle East, 10 North Africa, 18 Europe.
- **Colonial map.** Colonies take their ruling empire's colour (UK pink, France blue, Portugal green, Belgium gold, Spain orange, Italy purple …) with period names (French Sudan, Belgian Congo, Gold Coast …) until each independence date. The ruling countries are coloured too until 1976.

## Godot version: globe style (decided Dec 2026)

- **Stylised, not photographic.** No satellite imagery (no NASA Blue Marble).
- **Land:** flat, soft colours, one gentle colour per country. Relief is light shading only, so mountains read without looking like a photo. The shading comes from an elevation map (NOAA ETOPO1).
- **Sea:** calm, in one or two blues, slightly darker over the deep ocean, with a soft glow along coastlines.
- **Done carefully:**
  - clear country borders that change with the year
  - colonies in their empire's colour, with their period names
  - readable country and city names
  - clean route arcs for the player's airline and for rivals
- **No topography.** Land is flat, muted colour (no relief shading); the sea is one flat blue with a soft coastal glow.
- **Muted country colours**, not bright.
- **Territories missing from CShapes** (Greenland, the Faroes, Falklands, Bermuda, Guam, Macau, small island states and microstates) are added from Natural Earth (`data/map/extra_shapes.json`). Dependencies are drawn in their ruling country's colour, and small states as colonies until independence.

## Cities to add (requested by Luke)
- **Nuuk** (Greenland). Needs population and GDP figures like the other cities when the city list is next extended.
- **Names and cities** are drawn flat over the globe. Names never overlap: more important ones win (big countries and big cities first). Cities appear as you zoom in, by their importance at that date; capitals in bold.
- **Routes** are arcs that rise above the globe, higher for longer flights. The player's routes are bold in the livery's tail colour; rivals' routes are thin and faint in their own colours, and can be switched off.
- **When a game is running**, the globe shows its date, map and routes, with a "Next turn" button. Without a game, a year slider browses the map from 1945 to 2030.

## Godot version: interface (decided Dec 2026)
- **Look: "glass cockpit", solid (not see-through).** Dark slate panels, amber accent, Inter type. The globe fills the screen; menus open as panels from an icon rail on the left.
- **Top bar:** airline name, the date, and a cash box showing "$" and the amount (no "cash" label). No last-turn or fleet figures. "Next turn" on the right.
- **Map options, bottom right, always there:** my routes, all airlines' routes, my cargo routes and all cargo routes (when cargo exists), city names, country names.
- **Clicking a city** opens its menu, with a switch to show only the routes from that city on the map.
- **Other airlines:** an overview of public information (founded, owner, fleet by type, yearly passengers, revenue and profit from annual reports, where they compete with you), and a switch to show that airline's routes on the map.
- **Tables sort by clicking a column heading;** clicking again reverses. No separate sort button.
- **Wording:** "occupancy", never "load" or "load factor". Route profit shows without "/turn".
- **News pops up every turn.** Important items go first and stand out: geopolitical crises, airports opening, and upgrades at airports the player serves. Then the player's own airline, then rivals and the industry.
- Mockups: https://claude.ai/artifact/7fbDmadyi39Ki922McZo45
- **Wording:** say "turn", never "fortnight".
- **Aircraft are listed by tail number;** flights have flight numbers. No timeline bars on the timetable.
- **Fleet** has two tabs, Aircraft and Orders. The aircraft list shows tail number, type, route and status; seats, age, value, range, speed, hours flown, next check and ownership appear when an aircraft is selected. Orders show each order's quantity, dates, deposits, balance due and deliveries, with the tail number each new aircraft will get.
- **Finance** reads like real company accounts: income statement (with balance sheet, cash flow and loans tabs), this period against the last, costs in brackets, double-underlined net profit. Periods: turn, month, year, all time. Pie charts for costs by type and ticket revenue by route, beside the figures.
- **Other airlines** shows hubs and focus cities, and "shared routes" with each side's share of passengers.
- **City menu:** country, population and air travel demand at the top, then tabs: Overview, My routes, and Demand (destinations ranked by demand, who flies them, and an "Open route" button where the player doesn't).
- **Company: staff and operations (new mechanics, to build after the port).** Pay per staff group against the market sets morale, and morale changes operations: punctuality, reliability, service rating, staff turnover and strike risk. Also maintenance standard, training and staffing level, each with a visible effect.
- **Company: advertising (new mechanics, to build after the port).** Budget by channel (newspapers and magazines, radio, posters at airports and in cities, television once it exists in that country, sponsorships and events) and by country and city, with brand awareness per market that grows while spending and fades after.
- **Routes:** the selected route shows its own income statement for the last turn (tickets, mail and freight, each cost) with a cost pie chart. Finance no longer shows revenue by route.
- **City demand tab:** filter "Unserviced" only; no range filter.

### Interface: first build (Dec 2026)
- Every menu is built in the glass-cockpit style: Routes (with money breakdown), route editor (fares, on-board service, timetable), Timetable (all flights), Fleet (aircraft, orders, buy used, order new, lease), Finance (income statement, balance sheet, cash flow, loans), Company (staff and operations, advertising, service and loyalty, name and colours), Other airlines (list, rankings, public details, buy/merge/sell), News, turn report, city/hub menu.
- Company screens use the existing ported mechanics (pay per staff group, maintenance, training, sponsorship, catering, FFP), plus the new staff and advertising mechanics below.
- Aircraft get real-style registrations by country (G-ABCD, N123AA, PH-ABC, CCCP-12345…), from `data/registrations.json`.
- The player sets a two-letter flight code (default: the airline's initials) used in flight numbers.
- `Play.bat` builds and starts the game.

### Playtest 1 changes (Dec 2026)
- **No hand-holding text.** Screens show figures, warnings and errors only; explanatory sentences under controls and tables are gone. Keep it that way for new screens.
- **Esc menu:** Resume, Save game (3 slots), Load game (3 slots plus autosave), Settings (window/full screen, interface size, v-sync, autosave every turn / every year / off), Exit to main menu, Quit to desktop. "Load game" is also on the start screen. Saves live in the Godot user folder (`%APPDATA%\Godot\app_userdata\Airline Manager\saves`) and restore the random-number state, so a loaded game plays on exactly as it would have.
- **Lakes:** Natural Earth 1:10m lakes with islands, drawn above borders with a soft shoreline. Reservoirs appear in the year their dam was finished (unknown years: 1960). The Aral Sea and Lake Chad use their historic outlines until 1985 and 1974. Small lakes only show when zoomed in.
- **Staff (new mechanics, rules in `data/company.json`):**
  - Salaries are shown as money a year per person against the market rate, which follows the era and the home country's income.
  - Staffing level, from lean (−15%) to generous (+15%): changes crew, station and head-office costs and morale.
  - Morale, aircraft condition and staffing set **punctuality** (business travellers choose on it), **flights flown** (cancellations cost revenue), **service** (quality-minded and loyal travellers notice), and **staff leaving a year** (above the normal 8%, replacing people costs money: "Recruiting and training" in the accounts). Strike risk is shown as a chance per turn.
  - Tuned so each lever is a trade-off (averaged over 6 games, 5 years in): pay +10% ≈ +4% passengers for slightly less profit; pay −10% saves wages but loses passengers (in Beta 6 it was a free win); +15% staff ≈ +4% passengers and break-even; −15% staff loses money.
- **Advertising (new mechanics):** the player sets budgets per market (a country or a city) and channel: newspapers and magazines, radio, posters and billboards, television (from the year commercial TV began in that country), online (from 1997). Channel strength changes by era (press fades, online grows). Awareness in each market rises toward a level set by spending against the audience size and local wages, and fades when spending stops. Flying somewhere also makes people aware of you a little. Awareness across the network feeds the brand; on each route the brand is raised or lowered by how well known you are at its two ends. Advertising had almost no effect before communist countries opened up (Soviet bloc 1990, China 1979). Sponsorship stays as before.
- **Rivals** follow the same staff and operations rules. Their advertising keeps the Beta 6 level system (same costs and brand effect).
- **Classic mode:** with `Engine.Classic` set, none of the new rules run and the engine matches Beta 6 exactly; the JS comparison uses it.

### Playtest 2 changes (2026-12-11)
- **Start year 1946.** New games start on 1 January 1946 (turn 26); the world is simulated from 1945 so rivals are already flying.
- **Screen layout:** designed for 1080p and scaled up, so nothing is cut off at 1440p; smaller type and tighter tables throughout.
- **Logos:** the top-left corner shows the airline's logo in its primary colour (no colour block). 51 logos in `data/logos/` (white SVG shapes; mods can add more in `mods/logos/`), chosen on the start screen and in Company → Name and colours. The generated side-view aircraft drawings are gone; real renders come with the 3D aircraft stage.
- **Route planner** (replaces the old route editor):
  - A destination list from the chosen hub: passengers a week, business and holiday shares, distance, and who flies it. It is sortable and searchable, and you can also pick on the globe.
  - Then three columns:
    - **Market:** fuel stops, traveller types, peaks, the competition with seats, and demand by hour against free slots.
    - **Aircraft:** choose a type, then see only the airframes with room for a round trip. "+ Departure" fits a departure into the airframe's free time; departures can be nudged and set by day; the airframe's week is shown.
    - **Money:** fares against market fares; on-board food, drinks and comfort with the cost per passenger and the attraction each adds or takes away; a forecast with every cost line.
- **City screen:** no single "demand" number. It shows passengers a week by traveller type, holiday trips, the top destinations, income per head, and the peak season. Opening an office shows its opening and running costs together.
- **Fleet:** pick a maker and model, then see its airframes, sortable by age, condition, route and status, with a LEASED badge. Each airframe's weekly schedule opens in a pop-up.
- **Routes list:** distance and passengers a turn, sortable.
- **Map:** route lines are flat great circles. Cities you serve always show their dot. A globe button in the bottom right returns to the whole globe, and a small gear under it opens the map settings.
- **Turns:** Next turn has a menu to fly 1, 3, 6 or 12 months. It stops early if something needs a decision.
- **Advertising:**
  - Campaigns are set by level (Light 15%, Steady 30%, Strong 50%, Heavy 70%, Saturated 85% target awareness). Each level shows its cost in that market, which follows the market's size and wages each turn.
  - Markets can be a city, a country, or a **region** (for example Western Europe; reaches every country in it at 85% efficiency).
  - Awareness now builds slowly: 4% of the gap a turn and never more than 2 points a turn, so a name takes years.
- **Service and loyalty:** shows what service and punctuality add or take away for each traveller type, and what the frequent flyer program costs (1.5% of revenue) and brings (+12% for brand-loyal and business travellers). The old airline-wide catering setting is fixed at standard: on-board service is set route by route.
- **Aircraft news:** flight testing begins (18 months before service, or `firstFlight` in aircraft.json), orders open (a year before), and the first delivery names the launch customer. These are important items with a NEW AIRCRAFT tag and their own filter.
- **News screen** fixed (it was blank).

## Playtest 3 changes (Dec 2026)

New mechanics apply to the new rules only; Classic stays identical to Beta 6.

- **Interface:**
  - Advertising cards are now Brand, Advertising and Awareness (in the cities you fly to). The top level is called "Saturated".
  - Money is shown in that year's dollars everywhere, with no label.
  - The city view has no bloc line. Instead, the map settings offer **Colour by bloc** (West, Soviet bloc, China, non-aligned; colonies take their ruler's side).
  - A small hover box over a city shows its name, country, population, your flights a week and the number of airlines.
  - Clicks on windows never reach the globe.
  - Screens keep their scroll position when they refresh.
  - A multi-turn run can be stopped.
  - Profit bars show their value on hover.
  - Route lines are drawn as continuous strips.
- **Route planner:** the origin can be any hub or focus city. The week chart labels short flights and shows times on hover.
- **Fleet:** an hours-a-week column with a usage bar, average use per model, and route editing from an aircraft.
- **Airlines:** a search box. Your own airline is listed.
- **Company → Passengers:** passengers by turn, traveller type, cabin, local or connecting, domestic or international, and region, plus the busiest routes.
- **Ties between countries** (`data/ties.json`): colonial, language and migration links raise demand between the places they join. Examples: Spanish America–Spain, Brazil–Portugal, Quebec–France, the Maghreb–France, the Commonwealth–UK, Indonesia–Netherlands, Turkey–Germany (from 1965). Each tie has a strength and an optional start year.
- **Runways:**
  - Shorter flights need less runway: need = runway × (0.7 + 0.3 × stage / range).
  - Smaller airports lag less behind their level.
  - The city screen offers a paid runway extension of +1,500 ft. It takes 24 months and costs about $30M per 1,000 ft (2025 dollars), less in poorer countries.
- **Rescues and new airlines:**
  - A government rescue pays the airline's costs for about a year, and the airline then shrinks for a year.
  - A rescue makes the news at most once every 5 years per airline.
  - Real airlines start with 1.2–1.8× more cash depending on size, and startups with 1.6×.
- **Leasing:**
  - Rent follows the prime rate plus a margin that grows with aircraft age: about 1.8% of value a month around 1980.
  - Widebodies are 10% cheaper.
  - The deposit is 3 months.
- **Balance (the player scaled too easily):**
  - Brand age counts from an airline's real founding year.
  - Rivals are known where they fly.
  - Total borrowing is capped by net worth and profit.
- **Groups:**
  - **Shares:** buy shares of any rival you may own (flag carriers only from 1987), in 10% or 25% steps. Shares are 5% above value, and 30% above value beyond 50%. Selling returns 95% of value. Above 50% you control the airline.
  - **Dividends:** 30% of last year's profit, in proportion to your stake.
  - **Group menu:** it appears once you own part of another airline. It lists each holding with its figures and lets you buy or sell shares, put money in or take it out, give spare aircraft, merge or sell.
  - **Your own subsidiary:** set a name, kind (regional, holiday, network, or low-cost from 1978), home city, starting money and spare aircraft. With money only, it buys its first aircraft itself.

## Mail and freight on passenger flights (decided Dec 2026, new rules)

Luke wants this as a mechanic that shows only in the finances. There are no new screens. Settings are in `balance.json` → `mailCargo`.
- **Government mail pay:** each airline is paid on top of the mail rate for mail on routes touching its home country (and colonies), and at 30% on other routes. It is 1.5× the rate in 1945, fading to nothing by 1995.
- **More mail and freight:** mail demand is ×3 in 1945, falling to ×1. Freight demand is ×25 in 1945, rising to ×75 by 1990. Freight grows with city wealth.
- **Payload against range:** hold space falls on legs beyond 60% of the aircraft's range, down to 35% at full range. Widebodies' big holds carry much more. Until about 1970, mail also rides in empty cabin seats. Mail is loaded first.
- **Result across all airlines:**
  - Mail plus government pay is about 9% of revenue in 1951, 4% in 1966 and under 1% by the 1980s.
  - Freight is about 3% in the 1950s, 6–7% in the 1970s and 13–15% from 2000.
  - Margins are about 5 points higher.
  - Check with `SimCompare cargotest YEARS` (env OLDMAIL=1 for the old model).

## Sharing the game (Dec 2026)

- `tools/release/make-release.ps1` builds `builds/AirlineManager-Windows.zip`: the .exe, the .NET files, plain `data/` and `mods/` folders (so the shared game can be modded), credits, licences and a short readme. `builds/` isn't kept in git.
- The shared game reads `data/` and `mods/` next to the .exe; the project version reads them from the project. Both use the same saves folder.
- The game must stay free: the historical borders (CShapes 2.0) don't allow commercial use.
