# Flying Model & Cost Model (draft v1)

Note (Beta 6): this is the original Beta 1 design. The live rules are in web-beta6/engine.js, which has moved on (whole aircraft with hourly schedules from Beta 3, timetables from Beta 6, Beta 3+ cost changes). Use engine.js as the source of truth; this doc explains the reasoning.

How aircraft time is shared across routes, what each flight costs, and default fares. All money is calculated in **2025 US dollars** ("base dollars") and shown to the player in the dollars of the current year using the US CPI table. Numbers are first calibrations, to be tuned in playtesting. The calculator lives in `data-pipeline/costmodel.py`; aircraft data in `data-pipeline/aircraft.py`.

---

## 1. Flying model: aircraft time is shared

Unlike Air Tycoon, an aircraft is **not** tied to one route. Each aircraft offers a fixed amount of **flying time** that routes draw on.

- Each aircraft type has a maximum utilization (block hours per day). Examples: DC-3 7 h, 707 10 h, A320neo 11 h, 787-9 15 h.
- Block time = distance ÷ cruise speed + 30 minutes (taxi, climb, approach).
- Every flight is a round trip.

| Route | Aircraft | Block time | Daily round trip needs | Aircraft needed for daily service |
|---|---|---|---|---|
| ATL–MCO (650 km) | A320neo (11 h/day) | 1.3 h | 3.9 h | 0.36 |
| NYC–GRU (7,700 km) | 787-9 (15 h/day) | 9.1 h | 21.5 h | 1.44, so 2 in practice |
| Chicago–New York, 1948 (1,150 km) | DC-3 (7 h/day) | 4.8 h | 10.6 h | 1.51 |

---

## 2. Cost model

### 2a. Per flight (one leg)

| Cost | Formula (base dollars) | Notes |
|---|---|---|
| Fuel | block h × fuel burn (kg/h) ÷ 3.03 kg/gal × fuel price | Shocks in 1973–74, 1979–81, 1990, 2008, 2022, 2026 |
| Crew | block h × (cockpit crew × $180 + cabin crew × $55) × wage factor | Cabin crew = 1 per 50 seats. Early aircraft have 3–5 in the cockpit |
| Maintenance | (block h + 0.5) × 28 × max seats^0.7 × generation factor × age factor ÷ √(maintenance budget) | Generation: piston 1.6, early turboprop 1.4, first jets 2.2, second-gen jets 1.2, modern turboprop/glass 1.0, fly-by-wire 0.85 |
| Airport & handling | landing $4 × max seats × level fee + handling $1.50 × max seats + $5 per passenger (+$5 security from 2002) × level fee | Level fee: L1 ×0.5 … L5 ×1.5 |
| Navigation | $0.60 per km × √(max seats ÷ 150) | |
| Passenger service | $2 + $1.50 per block hour per passenger | |
| Sales & distribution | 11% of revenue until 1995, 9% 2000, 5% 2005, 3% from 2010 | |
| Liability insurance | $1 per passenger | |

### 2b. Per aircraft, per two-week turn

| Cost | Formula |
|---|---|
| Lease payment | value × 0.8%/month (narrowbody) or 0.65%/month (widebody) |
| Ownership | no cash cost; value drops ~5% a year |
| Hull insurance | 3% of value per year in 1945, 1.5% 1970, 1.0% 2000, 0.6% 2030 |

### 2c. Airline-wide overhead per turn

Head office, hubs, focus cities, stations, general admin as % of revenue, advertising (player-set), loan interest at real US rates.

### 2d. Wage factors

- Era: (US GDP per person that year ÷ 2025)^0.4, about 0.57× in 1950.
- Home country: (home GDP per person ÷ US)^0.6, between 0.25× and 1.1×.

### 2e. Fuel price (nominal $ per US gallon, approximate)

1945–1972 about $0.11–0.13 · 1974 0.30 · 1980 0.89 · 1981 1.04 · 1986 0.53 · 1990 0.77 · 1998 0.46 · 2000 0.80 · 2005 1.65 · 2008 3.05 · 2009 1.70 · 2011–13 about 3.00 · 2016 1.35 · 2019 1.95 · 2020 1.20 · 2022 3.30 · 2024 2.40 · 2025 2.15 · 2026 2.60, then level in real terms to 2030. Full table in world.js (W.FUEL).

---

## 3. Default fares

- Economy one way (base $) = era factor × (60 + 0.13 × long-haul factor × distance^0.9)
  - Era factor: 1945 3.6 · 1955 3.2 · 1965 2.8 · 1975 2.2 · 1985 1.8 · 1995 1.4 · 2005 1.1 · 2015+ 1.0
  - Long-haul factor: 1945 2.0 · 1965 1.8 · 1975 1.6 · 1985 1.4 · 1995 1.2 · 2005+ 1.0
- Business = economy × (1.8 + 0.25 × distance in thousands of km, capped at 8)
- First = business × 1.6
- Since Beta 5, about a quarter of the fare follows the fuel price.

## 4. Calibration examples

| Flight | Load | Cost per seat-km | Margin |
|---|---|---|---|
| A320neo ATL–MCO, 2025 | 82% | 11.5¢ | +12% |
| DC-3 Chicago–New York, 1948 | 71% | 2.9¢ | +14% |
| 707-320 New York–London, 1965 | 62% | 1.4¢ | +27% |
| 787-9 New York–São Paulo, 2025 | 82% | 5.6¢ | +12% |
