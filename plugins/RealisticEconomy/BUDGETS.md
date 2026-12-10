# Space budgets in 2020: the reference data

The user's table. It is the source for the funding amounts, the purchasing-power factors and the starting
Vehicle Assembly counts. When one of those is rebalanced, start here.

Billions of 2020 dollars a year, only the spending that is in the game's scope.

| | SpaceX | NASA | Roscosmos | China | ESA |
|---|---|---|---|---|---|
| R&D (new vehicles, technology) | ~0.8–1.1 | ~5.7 | ~0.9–2.25 | ~1.25–2.1 | ~1.4–1.7 |
| Exploration (science, Moon, Mars) | ~0 | ~5.2 | ~0.25–0.6 | ~0.8–1.4 | ~1.0–1.2 |
| Infrastructure | ~0.3–0.6 | ~1.0 | ~0.7–1.75 | ~0.5–0.85 | ~0.55–0.65 |
| Space stations | ~0 | ~2.0 | ~0.7–1.75 | ~1.25–2.1 | ~0.5–0.6 |
| Launch (operational rockets and flights) | ~0.4–0.6 | ~1.8 | ~0.6–1.5 | ~0.85–1.45 | ~0.2–0.25 |
| Telecom satellite production | ~0.2–0.4 | <0.1 | ~0.25–0.6 | ~0.65–1.1 | ~0.45–0.55 |
| **Total in scope** | ~1.7–2.7 | ~15.7 | ~3.4–8.5 | ~5.3–9.0 | ~4.1–4.9 |
| Telecom output (Starlink batch equivalents) | ~14 | 0 | ~0.3 | ~1.3–2 | ~0.25–0.45 |
| Rockets launched per year (bought from others) | ~22 (0) | 0 (8) | ~10 (0) | ~15–18 (0) | 5 (0) |
| Rockets in parallel production (with contractor share) | ~10–14 | ~2 (~9–12) | ~10–12 | ~12–18 | ~10–14 |

## How to read the ranges

- **The low end is the budget at market exchange rates, the high end at purchasing-power parity (PPP).**
  PPP factors used: Russia × 2.5, China × 1.7, euro area × 1.2, recalled from economy-wide 2020 figures.
  SpaceX's ranges are plain uncertainty; NASA has single figures.
- **Where the truth likely sits:** wages and local construction track PPP; imported electronics and
  materials track market rates. Labour-heavy rows (infrastructure, stations, launch operations) are
  probably nearer the high end, and satellite production with foreign components nearer the low end.

## Research: cost and output (the user's second table)

| | R&D (Int$ B a year) | Efficiency | Research points a year | Research factor (NASA = 1.0) |
|---|---|---|---|---|
| NASA | ~5.7 | 1.0 | ~5.7 | 1.0 |
| SpaceX | ~0.95 | ~5 | ~4.75 | ~0.85 |
| China | ~2.1 | ~1.1 | ~2.3 | ~0.4 |
| ESA | ~1.7 | ~0.85 | ~1.4 | ~0.25 |
| Roscosmos | ~2.25 | ~0.5 | ~1.1 | ~0.2 |

- **R&D** is what research really costs each organisation, in international (purchasing-power) dollars. It is
  the high end of the R&D row in the first table.
- **Efficiency** is research output per dollar, before any technology. Points = R&D × efficiency.

## How the game uses it (the user's decisions)

1. **Funding = the rows the game models.** Research at the R&D column of the second table; the other rows
   at market rates (the low end; purchasing power is applied to costs instead, see 3). Midpoints for SpaceX.
   - **Telecom satellite production counts for Solex only.** The other agencies' existing telecom
     satellites are treated as obsolete, and they get no budget for new ones.

   | $B a year, 2020 | Solex | NASA | Roscosmos | CNSA | ESA |
   |---|---|---|---|---|---|
   | Research | 0.95 | 5.7 | 2.25 | 2.1 | 1.7 |
   | Exploration | 0 | 5.2 | 0.25 | 0.8 | 1.0 |
   | Infrastructure | 0.45 | 1.0 | 0.7 | 0.5 | 0.55 |
   | Space stations | 0 | 2.0 | 0.7 | 1.25 | 0.5 |
   | Launch | 0.5 | 1.8 | 0.6 | 0.85 | 0.2 |
   | Telecom satellite production | 0.3 | 0 | 0 | 0 | 0 |
   | **Funding** | **2.2** | **15.7** | **4.5** | **5.5** | **3.95** |
   | 2026 (same real trend as before) | 3.85 | 13.5 | 3.15 | 9.35 | 3.55 |

   The tables have 2020 only. The 2026 values keep the trends the earlier schedule had (NASA −14 %, CNSA
   +70 %, Solex +75 %, ESA −10 %, Roscosmos −30 %).
2. **Probes and space telescopes cost about $500M** to build, so that the exploration budgets buy a
   realistic number of missions (`[Facilities] BuildTotals`).
3. **Purchasing power, at half its effect:** each non-American agency pays its money costs divided by the
   midpoint between 1 and its PPP factor (`[PPP] Factors`: Roscosmos 1.75, CNSA 1.35, ESA 1.1). The full
   factors (2.5, 1.7, 1.2) were tried first and made Roscosmos the richest company in launch terms.
   Not reduced: the research fee (already in international dollars) and materials bought on the market.
   Contract rewards and satellite, data-centre and colonist income are divided by the same factor (a company
   works for its own country first, at home prices); funding and market sales are unchanged. A laboratory's build cost is reduced (it is a
   building); its upkeep is not, because it is derived from the research fee.
4. **Research cost = the R&D column**, charged while a research runs, and funded by the same amount.
5. **Research speed follows research points (R&D × efficiency), with Solex as the reference**: Solex keeps
   the game's speed (about 57 points an hour at the start); NASA runs at 120 %, CNSA 49 %, ESA 30 %, Roscosmos
   24 %. The first version used NASA as the reference (the table's last column); it moved to Solex so that
   one company is the reference for both speed and laboratory size. The plugin takes only R&D and efficiency
   as inputs and derives the rest.
6. **Laboratories are how a slow agency catches up.** Every lab adds the same +3 points an hour, one per
   body, and nobody starts with one. What differs is the size of the lab a company needs: staff, power, build
   cost and materials are multiplied by Solex's efficiency divided by the company's (Solex 1, CNSA
   4.5, NASA 5, ESA 5.9, Roscosmos 10). **Upkeep is what 3 points cost in the company's own research**
   (fee × 3 ÷ its own points an hour): Solex $50M, CNSA $227M, NASA $250M, ESA $294M, Roscosmos $500M a year.
   The idea: Solex runs small efficient outposts, Roscosmos much
   larger facilities with more people who need more housing and supplies.
   Rejected on the way: labs as the unit of all research spending with several per body (it removed the
   reason to go to other bodies), +10 points per lab multiplied by efficiency (too far from the game's balance
   and too uneven between companies), and labs specialised by location.
7. **Vehicle Assemblies at the start = rockets in parallel production**, middle of the range: Solex 12,
   NASA 11, Roscosmos 11, CNSA 15, ESA 12. NASA's count includes its contractors (United Launch Alliance,
   Northrop Grumman), the figure in brackets (`facility_placements.yaml` in Realistic Rockets).
8. **Infrastructure** is funded but hardly charged yet: see "Infrastructure" in this folder's README.
