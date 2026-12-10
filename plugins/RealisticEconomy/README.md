# Realistic Economy

A BepInEx 5 plugin for Solar Expanse.

- **Goods** cost what they cost in reality.
- **Rockets** cost what real rockets cost.
- **The rest of the economy** is rescaled by the same factor, so the game stays as hard as vanilla.

It works together with the Teddit mod **Realistic Rockets** (`plugins\TedditMods\RealisticRockets`). That
mod sets real resource prices, realistic propellant per tonne to orbit and realistic build recipes.

---

## Why

In vanilla:

- **A launch is mostly propellant.** A Sparrow launch is about $15k of fuel plus $10k of metal.
- **Nothing costs money to build.** Rockets, ships and facilities only cost materials.
- **Goods are 3–150× cheaper than in reality.** Fuel is $70/t, metal $200/t, uranium $1,000/t.
- **The money scale is a toy one.** You start with $3–6M; a facility costs $10/day in upkeep.

In reality, propellant is a tiny part of what a launch costs:

| | Propellant share of launch cost |
|---|---|
| Expendable rockets | 0.2–0.6 % |
| Falcon 9, reused | ~1–2 % |
| Starship (target) | 30–50 % |

## The model ("option C": real prices, vanilla difficulty)

1. **Goods at real prices.** Fuel is $400/t, aluminium $2,000/t, electronics $300,000/t, and so on (table
   below). These are set in Realistic Rockets' `resources.yaml`.
2. **Rockets at real prices.** A Sparrow (Soyuz/Atlas V class) costs $40M, a Falcon 9 $50M to build plus
   $15M per reflight. These are the prices of an efficient builder; everyone starts at four times that
   (see "Who pays the listed price" below).
3. **x = MoneyScale = 2000.** That is how much more a Sparrow launch now costs per tonne than in vanilla
   ($2,050 → $4.0M per tonne).
4. **Everything else that costs or earns money is multiplied by 2000**, so your starting money still buys
   about as many Sparrow launches as in vanilla (about 250).

At ×2000 many values land on realistic figures:

- facility upkeep: about $7M a year;
- HQ: about $73M a year;
- starting money (World Government): $200B.

Two amounts are set in real dollars instead: research (each company's R&D budget) and the starting money of the five
funded companies (one month of funding). See "Research" and "Funding" below.

Contract rewards end up higher than real ones, because vanilla is generous.

## Resource prices (USD per tonne)

| Resource | Vanilla | Now | Basis |
|---|---|---|---|
| Fuel (propellant) | 70 | **400** | One price for every mix, oxidizer included (see below) |
| Oxygen | 50 | **150** | bulk LOX |
| Hydrogen | 100 | **3,000** | industrial ~$1,500–2,000, liquefied ~$4,000–6,000 |
| Nitrogen | 100 | **100** | bulk LN2 |
| CO2 | 400 | **100** | industrial CO2 |
| Water | 50 | **2** | Earth water. Its value in space comes from not having to launch it. |
| Volatiles | 800 | **500** | ammonia / methane class |
| Noble gas | 2,000 | **1,000,000** | xenon ~$3,000/kg, krypton ~$300/kg |
| Helium-3 | 10,000 | **20,000,000** | capped, see below |
| Metal | 200 | **2,000** | aluminium |
| Steel | 300 | **1,200** | structural ~$700, stainless ~$2,500 |
| Rare metal | 800 | **30,000** | titanium, nickel, cobalt, rare earths |
| Alloy | 4,000 | **40,000** | aerospace titanium alloys, superalloys |
| Silicon | 200 | **2,500** | metallurgical silicon |
| Glass | 400 | **1,000** | technical glass |
| Plastic | 1,600 | **2,000** | engineering polymers |
| Chips | 3,250 | **300,000** | bulk electronics, ~$300/kg |
| Uranium | 1,000 | **150,000** | uranium oxide; matches the game's consumption rates |
| Supplies | 750 | **5,000** | packaged food and consumables |
| Humans | 200 | **400,000** | MoneyScale × vanilla, set by this plugin (cost of recruiting crew or colonists) |

Energy is left alone because its units are unclear.

**Fuel is the blended price of a propellant mix, not the price of the fuel alone.** The game has one "fuel"
resource for every chemical rocket and ship, and it stands for fuel plus oxidizer. Most of that mass is
liquid oxygen, which is cheap (about $150/t):

| Mix | Fuel alone | Oxidizer : fuel | Blended |
|---|---|---|---|
| Methalox (Starship) | methane ~$400/t | 3.55 : 1 | ~$210/t |
| Kerolox (Falcon 9, Soyuz) | RP-1 ~$700–1,500/t | 2.3–2.6 : 1 | ~$300–530/t |
| Hydrolox (Delta IV, SLS core, Centaur) | LH2 ~$3,000–6,000/t | ~6 : 1 | ~$600–1,000/t |

$400/t sits in the kerolox range, above methalox and below hydrolox. A Falcon launch (520 t) then burns
$208k of propellant; SpaceX quotes $200–300k for a Falcon 9.

**Helium-3 is the one deliberate exception.** Real fusion-economy estimates are $1–5B per tonne. But the
game's He-3 mines produce thousands of times more than a real lunar mine could, and gas giants have huge,
fast deposits. At a real price, one He-3 mine would earn $500M a day and swamp the whole economy. At
$20M/t (vanilla price × MoneyScale) it is still by far the most valuable resource, with vanilla's balance.

## World market (`[Market]`, `src\Market.cs`)

The World Government's offers on Earth are the only market at the start, and they stand for the whole world
economy. A space programme is a small customer of that economy: in 2020 the world made 1.9 billion tonnes of
steel and 8 million tonnes of silicon. In vanilla the market behaves like a corner shop:

- **Offer size follows the last trade.** A new offer is between the last fulfilled amount × a minimum and a
  maximum multiplier, with a floor of 100 t. Buy 4 t of silicon and the next offer is 100 t; the log of one
  game shows silicon going from 55,854 t to 100 t after the first purchases, and staying there.
- **The stock is finite.** Offers come out of the World Government's own stock on Earth, which a few large
  purchases empty.
- **Every trade moves the price, and nothing moves it back.** A trade moves the clearing price towards the
  offer price by `quantity / (quantity + average recent trade) × multiplier`. The scale is your own trades,
  so the price climbs with each purchase whatever its size.

Now, for the resources in the table, on Earth only (offers on other bodies keep the vanilla rules):

| | Rule | Default |
|---|---|---|
| Offer size | a share of a year of world production, posted again the day after a trade | `OfferShare` 1 % (3.65 days of world production) |
| Stock and money | the World Government's stock is refilled before each refresh, and its money is kept above a floor, so neither limits an offer | `GovernmentMoney` $10T |
| Price impact | a trade moves the price by `quantity / (quantity + depth) × multiplier`, where depth is a share of a year of world production | `DepthShare` 10 % |
| Reversion | the price comes back to the base price (producers elsewhere adjust) | half-life `RevertHalfLifeDays` 180 |

What that means in play: buying a whole silicon offer (80,000 t, $200M) moves its price by 2 % at most (a
fifth of the gap between the offer price and the clearing price, which is up to about 10 %), a normal order
of a few thousand tonnes by a hundredth of that, and the offer is back the next day. Buying a full offer every day is buying 3.65 times the world's yearly
output: then the price does climb, as it should.

World production around 2020, in tonnes a year, of what each resource stands for at its price:

| Resource | t / year | Basis | Largest offer |
|---|---|---|---|
| Fuel | 4,000M | refined petroleum products; liquid oxygen is not the limit | 40M |
| Oxygen | 300M | industrial oxygen (mostly for steelmaking) | 3M |
| Hydrogen | 90M | IEA, 2020 | 900k |
| Nitrogen | 150M | industrial nitrogen | 1.5M |
| CO2 | 230M | CO2 used by industry (IEA) | 2.3M |
| Water | 4,000,000M | world freshwater withdrawals | 500M (the cap) |
| Volatiles | 500M | ammonia 180M + liquefied natural gas 360M | 5M |
| Noble gas | 600 | krypton ~500 + xenon ~70: a real bottleneck for electric propulsion | 100 (the floor) |
| Helium-3 | 1,000 | **demand**, not production: what the world's primary energy would burn in D–He-3 fusion | 100 (the floor), bought only |
| Metal | 65M | primary aluminium | 650k |
| Steel | 1,880M | crude steel | 18.8M |
| Rare metal | 3M | nickel 2.5M + titanium, cobalt, rare earths | 30k |
| Alloy | 0.5M | titanium mill products and superalloys | 5k |
| Silicon | 8M | silicon metal and ferrosilicon (USGS) | 80k |
| Glass | 150M | flat and container glass | 1.5M |
| Plastic | 370M | all plastics | 3.7M |
| Chips | 10M | electronics: a $2–3T market at $300/kg | 100k |
| Uranium | 60k | yearly reactor requirements | 600 |
| Supplies | 600M | packaged food: a $3T market at $5/kg | 6M |

Decisions and limits:

- **Helium-3 is bought, never supplied** (`NoSupply`): Earth has none. The World Government sells back only
  what it bought. Its demand caps what Earth absorbs: an offer of 100 t at most ($2B), and selling a whole
  one moves the price most of the way to the offer price, so dumping helium-3 lowers its price quickly.
- **Humans, energy and unlisted resources keep the vanilla market.**
- **The floor of 100 t per offer is the game's** (`minAmountInOffer`), so the two scarce resources (noble
  gas, helium-3) get offers larger than 1 % of their year.
- **Buy offers refill more slowly than sell offers.** The game always replaces a sell offer on a refresh but
  may keep a partly used buy offer until it is a few weeks old. Left as it is: replacing it by hand would
  raise a "new offer" notification every day.
- **AI companies use the same offers**, so they no longer run short on Earth either.
- **Rejected: an infinite stock at a fixed price.** Simpler, but selling a million tonnes of asteroid metal
  should move the world price, and now it does, in proportion.
- **Saves:** applied on load. Prices that drifted in an old save come back with the half-life.

## Launch vehicles (real dollars)

Build cost is the TOTAL hardware cost: materials at market price plus money. Reusable rockets also pay a
per-flight fee on every launch, for refurbishment, expended parts and operations.

The "Build" column is the reference price. What a company really pays is in "Who pays the listed price"
below; the $/t columns use the reference price.

| Rocket | Build | Fee per flight | Propellant, full launch | $/t to orbit | Vanilla $/t | Change | Propellant share |
|---|---|---|---|---|---|---|---|
| Sparrow | $40M | — | $112k (280 t) | 4.0M | 2,050 | x1,955 | 0.3 % |
| Hawk | $150M | — | $250k (625 t) | 6.0M | 295 | x20,400 | 0.2 % |
| Falcon | $50M | $15M | $208k (520 t) | 0.76M | 667 | x1,136 | 1.4 % |
| Eagle | $90M | $18M | $1.8M (4,600 t) | 66k | 263 | x251 | 9 % |
| Pelican | $320M (auto) | $18.4M | $9M (3,000 t H2) | 23k | 250 | x91 | 33 % |
| Magpie | $660M (auto) | $29.5M | $14.4M | 11k | 120 | x91 | 33 % |
| Teratorn | $1.8B (auto) | $92M | $45M | 6.9k | 75 | x91 | 33 % |
| Condor | $2.0B (auto) | $10M | $12M (30,000 t) | 14.7k | 70 | x210 | 55 % |
| Al-Ice (small / heavy) | $10M / $25M (auto) | — | — | 250k | 125 | x2,000 | — |

The player's rockets burn that whole load on every launch, full or not (launch rule `LvFullTanks` in
Realistic Spacecraft).

**Eagle is one Starship launch** (300 t: a Stratos with 150 t of cargo and almost no fuel). Per tonne of
cargo that is $132k. A fully fuelled Stratos takes nine launches, the ship plus eight tanker flights to a
low-orbit station: about $178M. AI companies fly the whole campaign as one launch (1,500 t, 45,000 t of
propellant, Realistic Spacecraft `AiCampaignLaunchers`) and pay one fee: $36M, or $24k/t.

"auto" means MoneyScale × vanilla build cost. Vanilla $/t counts the hardware of expendables and only the
fuel of reusables.

How these were set:

- **Sparrow and Hawk:** real expendable prices. Soyuz-2 is about $35–80M, Atlas V 551 about $150M.
- **Falcon:** Falcon 9 costs about $50M to build. A reflight costs about $15M: a new upper stage,
  refurbishment and recovery. Reused, it is about 5× cheaper per tonne than the Sparrow.
- **Eagle (Super Heavy):** about $90M to build, with an $18M fee per launch. The fee was set when one Eagle
  launch stood for a whole refuelling campaign (45,000 t, propellant half the marginal cost). The user kept
  $18M when Eagle became a single launch: cargo to low orbit costs about what it did, and a fully fuelled
  Stratos costs five times more ($178M instead of $36M). Rejected: $2M (campaign cost unchanged, but cargo
  to orbit five times cheaper) and $8M.
- **Speculative nuclear launchers:** their fees keep their vanilla cost per tonne relative to a full Stratos
  on Eagle with one fee ($24k/t, what AI companies still pay), which preserves the vanilla progression.
- **Condor:** can't follow that rule. Its real propellant alone ($8k/t) costs more than the rule allows
  ($6.4k/t). Its $10M fee is about half Eagle's: a next-generation design that is cheaper to turn around,
  but not by a token amount. It lifts a full Stratos in one launch for $22M, where Eagle needs nine launches
  and $178M. At $14.7k/t it is dearer than the Magpie ($11k/t). In vanilla it was the cheapest rocket of all.

### Who pays the listed price (`VehicleBuildCostScale`)

The user's rule: every launch vehicle and spacecraft costs **4 × its listed total** to build
(`VehicleBuildCostScale` = 4). Two things divide that back out, both applied by the Realistic Spacecraft
plugin ("Build rules" in its README), which also makes the same vehicles four times slower to build:

- **Improved Stack Assembly** halves the build cost.
- **Solex** pays half of what anyone else would.

| Builder | Sparrow | Hawk | Falcon | Eagle | Iris | Stratos |
|---|---|---|---|---|---|---|
| Without Improved Stack Assembly (NASA and ESA at the start) | $160M | $600M | $200M | $360M | $48M | $672M |
| With it (Roscosmos and CNSA at the start) | $80M | $300M | $100M | $180M | $24M | $336M |
| Solex without it | $80M | $300M | $100M | $180M | $24M | $336M |
| Solex with it (as at the start) | **$40M** | $150M | **$50M** | $90M | $12M | $168M |

So the listed, real-world prices are what the efficient builder with the efficient production line pays.
The gap has a real basis: NASA's own cost model put the development of Falcon 9 at about $4B under
traditional contracting, against about $400M actually spent, and the expendables of the old contractors
(Delta IV Heavy ~$350M, Ariane 5 ~$170M, SLS over $2B) cost several times what a comparable Falcon does.

Materials and money both grow: Realistic Spacecraft multiplies the build materials by 4
(`[Production] BuildMaterialScale`), and this plugin sets the money part so that materials + money is
4 × the listed total. The game applies research and company discounts to the whole price, materials
included.

**Per-flight fees follow the same rule** (`FeesFollowBuildCost`): the listed fee × 4, then × the company's
build-cost factor for that rocket. A reflight is mostly a new upper stage and refurbishment work, which
come off the same production line as the rocket.

| Builder | Falcon fee | Eagle fee | Condor fee |
|---|---|---|---|
| Without Improved Stack Assembly | $60M | $72M | $40M |
| With it, or Solex without it | $30M | $36M | $20M |
| Solex with it | **$15M** | **$18M** | $10M |

Any build-cost research for the rocket counts: Improved Reusable Rockets (−25 % on Falcon and Eagle) adds
to Improved Stack Assembly, which brings Solex's Falcon reflight to $7.5M.

The fee is shown where it matters: every rocket tooltip has a "Fee per flight" row with the amount the
player would pay, and in the mission planner the fuel estimate's tooltip has a "Launch fee" line for the
rockets of that launch (`src\FeeUi.cs`).

## What is multiplied by 2000

| What | Vanilla | Now |
|---|---|---|
| Starting money (new games) | World Government $100M | $200B (the five funded companies start with one month of funding instead, see "Funding") |
| Contract money rewards | $15k – $1.5B | $30M – $3T |
| Facility upkeep (typical) | $10/day | $20,000/day (about $7M a year) |
| HQ upkeep | $100/day | $200,000/day |
| Research | $300/day | not scaled: each company's real R&D budget, see "Research" |
| Colonist income | $0.50 per person per day | $1,000 |
| Commsat income | income curve | not scaled: real Starlink figures, see below |
| Price of humans | $200 | $400,000 |
| Fixed monthly costs, overdraft limit | 0 in this game version | scaled if a future version uses them |

**The World Government is included** because it is the market's counterparty and has to afford real-price
trades.

## Communication satellites (Starlink)

Communication satellites are the one facility priced in real dollars instead of 2000 × vanilla, because a
real business gives the numbers. **One unit = one Falcon 9 load of Starlink satellites** (about 24 V2 Mini).
One human resource is one person.

| | Vanilla (× 2000) | Now | Real-world basis |
|---|---|---|---|
| Build cost | $212M | **$25M** | About 24 satellites at about $1M each. The launch is paid separately. |
| Capacity | 100 people | **25,000 people** | Starlink had about 9 million subscribers on about 9,000 satellites in 2025: about 1,000 per satellite. |
| Income | curve, $200k a month for the first unit | **$100 per person per month** | What a subscriber pays (2025 revenue of about $10–12B over about 8 million subscribers, hardware and business customers included). |
| Market | curve up to 1 million people | full price up to **100 million people**, ceiling of $25B a month at 500 million | Analysts put satellite broadband at 50–200 million subscribers. |
| Upkeep | $0 | **$40,000 a day** ($14.6M a year) | Satellites last about 5 years: replacing them and their launch is about $8M a year. Ground stations, network and support are about $6.6M a year. |

A full unit earns $30M a year for $14.6M of upkeep. With a Falcon reflight ($15M) on top of the $25M build,
it pays for itself in about 2.6 years. A unit with nobody to serve only costs upkeep.

How the game uses these (unchanged game logic):

- Satellites serve the body their orbit belongs to. Each company's capacity first covers its own people there.
  Spare capacity then covers other companies' people who have no coverage, and the company with the spare
  capacity is paid for them.
- **Around Earth the customers are the World Government's population.** The daily coverage pass
  (`ObjectInfo.UpdateCommSatsDistribution`) loops over every company's data on the body with no exception
  for the World Government, and counts each one's human stock there. Checked in a save: the World Government
  holds its humans as a normal stock on Earth, and its life-support flag, which would zero the count, is off
  (the life-support update skips every company but the player). Realistic Rockets raises that stock from 8 million to 8 billion in new games
  (`starting_resources.yaml`), so the market size, not the population, is the limit.
- All of a company's satellites around one body are paid together, by people served. The income curve is
  linear up to the market size, so every unit earns the same until then.
- People with coverage grow up to 10 % faster (vanilla value, unchanged). Only the player's population grows.
- Off Earth a unit only pays where 25,000 people live: $100 a month is small next to colonist income
  ($1,000 per person per day).

The satellites come as a cargo module (`module_commsat`, defined by Realistic Rockets) that is built on the
ground and deployed on delivery to an orbit; the satellite facility can still be built in orbit directly.
Both cost the same. Solex starts new games with 2 units in Earth orbit (`facility_placements.yaml`).

A satellite registers its capacity with its body when it is loaded or placed. Both can happen before the
periodic scaling pass on the first load after launching the game, so a prefix on
`CommSatFacility.OnAfterLoadState` and `set_Enabled` sets the descriptor first.

## Funding

The player's company receives a yearly budget, paid a little every day. Space agencies live on public
budgets, not on contracts alone, and those budgets differ a lot and move over time.

The amounts come from the user's tables of 2020 space budgets, stored with their reading notes in
[`BUDGETS.md`](BUDGETS.md). Only what the game models is funded:

| $B a year | Research | Exploration | Infrastructure | Stations | Launch | Satellites | **2020** | 2026 |
|---|---|---|---|---|---|---|---|---|
| NASA | 5.7 | 5.2 | 1.0 | 2.0 | 1.8 | 0 | **15.7** | 13.5 |
| CNSA (China) | 2.1 | 0.8 | 0.5 | 1.25 | 0.85 | 0 | **5.5** | 9.35 |
| Roscosmos | 2.25 | 0.25 | 0.7 | 0.7 | 0.6 | 0 | **4.5** | 3.15 |
| ESA | 1.7 | 1.0 | 0.55 | 0.5 | 0.2 | 0 | **3.95** | 3.55 |
| Solex (SpaceX) | 0.95 | 0 | 0.45 | 0 | 0.5 | 0.3 | **2.2** | 3.85 |

- **Research is funded at what it costs the company** (see "Research"), so running research is neutral for
  the budget and stopping it frees that money.
- **Satellite production is funded for Solex only.** The other agencies' telecom satellites of 2020 are
  treated as obsolete: no satellites at the start and no budget for new ones.
- **The other rows are at market rates, not PPP:** the low end of each range in the table. What the money
  buys locally is handled on the cost side (see "Purchasing power" below).
- **Solex:** Starlink revenue is left out because communication satellites earn it in game.
- **Over time:** the amount changes linearly between two years of the schedule. It stays flat before the
  first year and after the last (nobody knows the 2040 budgets; add years in the config to change that).
  The table has 2020 only; the 2026 values keep each budget's real trend (NASA −14 %, CNSA +70 %, Solex
  +75 %, ESA −10 %, Roscosmos −30 %).
- **Not multiplied by MoneyScale.** These are real dollars, like rocket and satellite prices.
  `[Funding] Scale` multiplies them all.
- **Starting money is one month of funding** (`[Funding] StartingMoneyMonths` = 1, so one twelfth of the
  yearly amount at the start date): NASA $1.31B, CNSA $458M, Roscosmos $375M, ESA $329M, Solex $183M in
  2020. ×2000 gave $8–12B, which for ESA was two years of budget in the bank on day one; an agency does not
  hold reserves like that, it spends what it is given each year. The World Government keeps ×2000 (it is the
  market's counterparty) and the Debug Agency keeps its own configured amount. 0 restores ×2000 for all.
- **Player only.** AI companies have infinite money, and their income figure feeds their pricing decisions.
- **In the UI:** the funding is part of the monthly balance and has its own "Funding" row in the balance
  tooltip (English only). Nothing is stored in the save: the amount is computed from the game date.

## Purchasing power (`[PPP]`)

A dollar of budget buys more engineers and concrete in Russia or China than in the United States. The
table's ranges show it: the high end of each is the low end times the country's purchasing-power factor.
The game models that on the cost side: **the player's company pays its money costs divided by its
factor.**

| Company | Economy-wide PPP factor | Factor used (half the effect) |
|---|---|---|
| NASA, Solex | 1 | 1 |
| ESA | 1.2 | **1.1** |
| CNSA | 1.7 | **1.35** |
| Roscosmos | 2.5 | **1.75** |

- **Half the effect** (the user's decision): the midpoint between 1 and the full factor. Wages and local
  construction follow purchasing power, imported electronics and materials follow market rates, so the truth
  sits between the two ends of the table's ranges. The full factors were tried first: with Improved Stack
  Assembly on top, Roscosmos could buy more rockets than NASA.
- **Reduced:** the money part of every build cost (rockets, ships, parts, facilities, laboratories,
  satellites), upkeep and per-flight fees.
- **Not reduced:** the research fee, which is already an amount in international dollars, and materials, fuel
  and people bought on the market, which trade at world prices. A build's materials are counted at full
  price, and only the rest of its total is divided.
- **Not changed:** every income (funding, contracts, communication satellites, colonists, sales).
- A Sparrow for Roscosmos with Improved Stack Assembly: $80M ÷ 1.75 = $46M. A $500M probe: $286M.
- The prices and upkeep shown in the game are the reduced ones.
- **Player only**, like funding: the factor applied is the played company's, and AI companies have infinite
  money anyway. The values are set again when another company is played.

## Probes and space telescopes (`[Facilities] BuildTotals`)

| Build | 2000 × vanilla | Now |
|---|---|---|
| Probe (`module_space_probe`, and the hidden ground probe) | $9.5M ($30M) | **$500M** |
| Space telescope (`module_hubel_telescope`, `build_space_telescope`) | $62M | **$500M** |

A planetary probe is a programme, not a part: NASA's Discovery missions are capped near $500M (InSight
about $830M with launch, Lucy about $560M), ESA's medium-class missions near €550M, and a small space
telescope such as TESS or Kepler cost $300–700M. At $9.5M a probe was noise in a budget with $5.2B a year
for exploration; at $500M that budget buys about ten missions a year before launch costs, and the launch is
again the smaller part of a mission, as in reality. The ground observatory keeps 2000 × vanilla ($129M).

## Infrastructure (analysis, nothing changed yet)

The funding includes the table's infrastructure row, but the game charges little of it. Upkeep of what a
company starts with, in dollars a year:

| | Assemblies | Starting upkeep (before PPP) | After PPP | Infrastructure funding | Charged |
|---|---|---|---|---|---|
| NASA | 11 | ~$130M | $130M | $1.0B | 13 % |
| Solex | 12 | ~$140M, plus $29M for 2 satellite units | $170M | $0.45B | 37 % |
| ESA | 12 | ~$140M | $125M | $0.55B | 23 % |
| CNSA | 15 | ~$160M | $120M | $0.5B | 24 % |
| Roscosmos | 11 | ~$130M | $75M | $0.7B | 10 % |

(About $50M for the starting base, measured in a game log, plus $7.3M per extra assembly and $2.2M per
solar array.) So $0.3–0.9B a year of infrastructure money is free for rockets and probes. Ways to close
the gap, from least to most intrusive:

1. **Real upkeep for the big fixed assets.** A launch site with its range and ground systems costs
   $100–500M a year (NASA's Exploration Ground Systems alone is about $500M); a rocket factory's standing
   workforce costs about $150k a head. Launch pad $150M a year and Vehicle Assembly $40M a year would charge
   NASA about $0.6B, Solex $0.65B, and, after PPP, ESA $0.57B, CNSA $0.58B and Roscosmos $0.35B. The
   infrastructure budget then becomes a choice: an idle assembly line is worth scrapping.
2. **Wages.** Charge each person on staff a salary. At $80k a year NASA's 11,900 people cost $0.95B and
   Roscosmos's, after PPP, $0.54B. This is the closest to reality, but the labour is already inside the
   rocket prices, so the 4 × build cost would have to come down with it.
3. **A fixed institutional cost per company** (field centres, tracking networks) through the game's unused
   `constCostsPerMonth`. It matches the table exactly and gives the player nothing to decide.

## Research (`[Research]`, `src\Research.cs`)

The user's design, from the second table in [`BUDGETS.md`](BUDGETS.md). Organisations differ in what they
spend on R&D and in what a dollar of it produces; the game shows both.

**Two inputs per company, everything else derived.** The inputs are the R&D budget (`CostPerYear`) and the
research output per dollar (`Efficiency`). **Solex is the reference** (`ReferenceCompany`): it researches at
the game's own speed and its laboratory is the game's own lab.

| | Research fee ($B a year) | Output per dollar | vs Solex | Research speed | Own points an hour | Lab size |
|---|---|---|---|---|---|---|
| Solex | 0.95 | 5 | 100 % | **100 %** | 57 | × 1 |
| NASA | 5.7 | 1.0 | 20 % | **120 %** | 68 | × 5 |
| CNSA | 2.1 | 1.1 | 22 % | **49 %** | 28 | × 4.5 |
| ESA | 1.7 | 0.85 | 17 % | **30 %** | 17 | × 5.9 |
| Roscosmos | 2.25 | 0.5 | 10 % | **24 %** | 13.5 | × 10 |

- Research speed = (fee × output per dollar) ÷ Solex's.
- Lab size = Solex's output per dollar ÷ the company's.

### Home research

- **Fee:** the company's real R&D budget, charged as a flat daily fee while any research is in progress,
  whatever the research (the game's mechanism; nothing is charged while the slot is empty). It is in
  international dollars, so the purchasing-power factor does not divide it. The funding includes the same
  amount. The difficulty's upkeep multiplier applies on top. Companies not listed (Debug Agency) pay
  `[General] ResearchCostPerMonth` ($80M a month).
- **Speed:** the game's speed times the research speed above. Solex keeps the game's speed (about 57 points
  an hour at the start, `ReferencePointsPerHour`). Improved Stack Assembly (1,200,000 work-hours) then takes
  NASA about 2.0 years, Solex 2.4, CNSA 4.9, ESA 7.9 and Roscosmos 10, before laboratories. AI companies get
  the factor too.
- **The reference was NASA at first** (NASA = the game's speed, Solex 85 %). It moved to Solex so that one
  company is the reference for both the speed and the laboratory; every company researches about 18 %
  faster than under the first version.
- **Why SpaceX is 5:** it developed Falcon 9 for about a tenth of what NASA's cost model predicted, with a
  fraction of the staff. Why Roscosmos is 0.5: a large, old institutional base and little that was new in
  the 2010s.

### Laboratories

Every laboratory adds **+3 research points an hour** for everyone (the vanilla value; the station
Laboratory Module adds 1), and a body takes one lab. That is small for NASA (+4 %) and large for a slow
agency (+22 % for Roscosmos), so **laboratories on more bodies and stations are how the slower agencies
reach parity.**

What differs is the lab each company needs for those 3 points. Its size multiplies staff, power, build cost
and materials. Its upkeep is what 3 points cost in the company's own research:

| | Size | Staff | Build cost (after PPP) | Own research | Upkeep a year | Speed gain from one lab |
|---|---|---|---|---|---|---|
| Solex | × 1 | 18 | $149M | $0.95B for 57 points | $50M | +5 % |
| CNSA | × 4.5 | 82 | $677M ($502M) | $2.1B for 27.7 | $227M | +11 % |
| NASA | × 5 | 90 | $745M | $5.7B for 68.4 | $250M | +4 % |
| ESA | × 5.9 | 106 | $876M ($797M) | $1.7B for 17.3 | $294M | +17 % |
| Roscosmos | × 10 | 180 | $1.49B ($851M) | $2.25B for 13.5 | $500M | +22 % |

- **Solex runs small, efficient outposts; Roscosmos runs large facilities** with ten times the people, who
  off Earth need ten times the housing and supplies. Nothing extra is needed for that: the game already makes
  staff need habitats and life support.
- **Upkeep = research fee × 3 ÷ the company's own points an hour** (the user's rule): a lab's 3 points cost
  exactly what 3 points of the company's home research cost. Like the research fee it comes from, it is not
  divided by the purchasing-power factor; the lab's build cost is, since the lab is a building. It is charged
  all the time (a lab that is not needed can be switched off or scrapped), while the fee stops when no
  research runs. The own points are `ReferencePointsPerHour` (57, measured from saves) × the research speed,
  which makes the upkeep exactly Solex's $50M × the lab size. The station module, with 1 point, costs a third.
- **Nobody starts with a laboratory.** In the game's start saves only ESA has one; it is removed in new
  games (`RemoveStartingLabs`), so the first lab is an early investment for every company. The research lab
  is buildable from the start. Building one costs about three years of its upkeep (less with a
  purchasing-power factor), so both the build and the running cost weigh on the decision.
- **Research makes the big labs leaner.** The game's own techs reduce crew requirements (five techs, 35 % in
  total) and upkeep (four techs), assuming they apply to labs as to other facilities (not verified).
- **The lab's data is shared by all companies**, so the sizes are the played company's. AI companies get the
  same +3 a lab and their costs do not matter (infinite money).

Decisions on the way (the user's): one lab per body stays, to keep the reason to go elsewhere; +3 a lab
stays, to keep the game's balance; no specialisation of labs by location; the observatory research boost in
the game's code (a 30-day doubling that nothing triggers) is left alone.

## Company screen (`[CompanyScreen]`, `src\CompanyScreen.cs`)

The new-game screen lists each company's traits. The game's lists describe vanilla and are partly wrong with
these mods (ESA no longer starts with a research lab, Solex no longer has Improved Reusable Rockets), so the
plugin replaces them, in English, for the five funded companies:

- **Funding line:** the 2020 amount and, for a company with a purchasing-power factor, the reduction of its
  build costs, upkeep and fees ("−43 %" for Roscosmos's 1.75).
- **Research line:** the yearly fee, the speed, the efficiency per dollar and the laboratory size and upkeep,
  each as a percentage of Solex's (the reference company).
- **Lines written in the config, one entry per company:** what the other mods give it: Solex's −50 % build
  cost and time (Realistic Spacecraft), starting research (Starting Tech Rules), starting Vehicle Assemblies,
  stations and satellites (Realistic Rockets). **These lines are text: edit them when those mods change.**

Every modifier is shown as a percentage, and the list is kept short: the screen has room for a few lines.

The Debug Agency keeps the text its own plugin gives it.

## Build costs (facilities, ships, ship parts)

**Total cost = 2000 × the vanilla cost** (vanilla materials at vanilla prices). The materials, which now
follow realistic recipes from Realistic Rockets, are paid at real market prices. Everything else is a
money cost for labour, equipment and overheads.

Spacecraft are then multiplied by `VehicleBuildCostScale` (4) like the rockets: the ship totals below are
the reference prices, paid by Solex with Improved Stack Assembly ("Who pays the listed price" above).
Facilities and ship parts are not multiplied.

| Build | Vanilla materials | Total now | Of which real-price materials |
|---|---|---|---|
| Launch pad | $24k | $48M | ~$5.2M (12 t of electronics is $3.6M) |
| Research lab | $74.5k | $149M | ~$5M |
| HQ | $200k | $400M | ~$22M |
| Iris | $6k | $12M | ~$46k |
| Stratos | $84k | $168M | ~$2.7M |
| Centaur | (assigned $12k) | $24M | ~$0.1M |
| Hestia crew capsule (added ship) | (assigned $20k) | $40M | |
| Perseus robotic lander (added ship) | (assigned $18k) | $36M | |
| Artemis lunar lander (added ship) | (assigned $60k) | $120M | |

The three ships Realistic Rockets adds have no vanilla cost, so they are assigned one on the same scale
(`tools\gen_recipes.py`, compiled into `src\VanillaValues.cs`): a capsule above the Centaur stage ($24M) and
well under Stratos ($168M), the robotic lander at a Centaur plus its aeroshell lander, and the crewed lander
at three capsules. A Soyuz spacecraft cost about $50M and the real crewed landers cost far more; like
the other ships these are reference prices, which only Solex with Improved Stack Assembly pays (others pay
2 to 4 times as much).

Even at real prices, raw materials are a small share of what hardware costs, as in reality.

**Ships made of parts:** a ship's price is its hull plus its parts. The parts get their own ×2000 rule, so
custom designs are priced consistently, and the hull carries the rest of the ship's money cost.

**Placeholder entries** with absurd vanilla amounts (1e23 helium-3 and similar) are left alone.

## What changes in play

- **Building in space with local materials is very valuable.** Launching costs $0.76–6M a tonne early on,
  while the metal itself is worth $2,000.
- **Selling bulk raw materials (metal, steel, water) earns little** compared with upkeep. Real mines
  produce thousands of tonnes a day; a game mine produces about one.
  - Exotic goods still sell well: electronics, noble gas, helium-3.
  - This is the realistic logic: mining in space is for using things in space.
- **Refineries:** the fuel refinery's vanilla recipe (90 t of hydrogen + 30 t of oxygen → 120 t of fuel)
  now turns $275k of inputs into $48k of fuel. Making fuel only pays where it saves a launch.

## Balance decisions and trade-offs

1. **Expendables go up about 2000×. Reusables go up less**, because reusability is where real launch
   costs fall:
   - Falcon: x1,136.
   - Eagle: x251.
   - The nuclear launchers: x91.
   - Condor: x210.

   Once you have Eagle, launches are about 8× cheaper relative to the rest of the economy than in
   vanilla, and about 20× with the nuclear launchers. That is the "Starship effect". If the late game
   feels too easy, raise the fees.
2. **The Hawk goes up x20,400.** Its vanilla 200-tonne payload was the unrealistic part. It is now a real
   heavy expendable at about 1.5× the Sparrow's cost per tonne (Atlas V 551 vs Soyuz).
3. **Build costs include money even when you mined the materials yourself.** That money stands for labour
   and equipment. Set `BuildCostScale` to `0` to go back to vanilla totals.
4. **Humans are priced like a service.** Colonist income is scaled, so their price is too.
5. **The AI is unaffected by costs.** Every AI company gets infinite money from the game. What does reach
   the AI: each company's research speed factor ("Research"), and the longer vehicle build times and the
   starting Vehicle Assemblies set by the other mods.

## Saves

- **New games** are scaled automatically. Start a new game after changing MoneyScale.
- **Old saves:** `ScaleMoneyOfNextLoadedSave` (on by default) multiplies the money in the first save you
  load by MoneyScale, once, then switches itself off. It assumes a vanilla save. A save that was already
  scaled under the earlier ×200 model would get ×2000 more, so for those, start a new game instead.

## Config

`BepInEx\config\local.solarexpanse.realisticeconomy.cfg`. Restart the game after editing. BepInEx keeps your
existing values when defaults change, so the file was updated by hand for the ×2000 model.

| Setting | Default | Meaning |
|---|---|---|
| `Enabled` | true | Turns the plugin on or off. |
| `MoneyScale` | 2000 | x. |
| `BuildCostScale` | 1 | Build total = (1 + (x − 1) × this) × vanilla cost. 0 = vanilla totals. |
| `VehicleBuildCostScale` | 4 | Multiplies the total build cost (materials + money) of every launch vehicle and spacecraft. 1 = everyone pays the listed prices. The materials have their own factor in Realistic Spacecraft. |
| `ScaleHumanPrice` | true | Scale the price of humans. |
| `ScaleMoneyOfNextLoadedSave` | true | One-shot conversion of an old save, described above. |
| `LogLaunchFees` | true | Log each per-flight fee. |
| `FeesFollowBuildCost` | true | Fees are multiplied by `VehicleBuildCostScale` and by the company's build-cost bonuses. false = the listed fees for everyone. |
| `[LaunchVehicles] <id>` | see table | `totalBuildCost, perFlightFee`, before `VehicleBuildCostScale`. `auto` = MoneyScale × vanilla build cost. |
| `[CommSats] Enabled` | true | Real prices for communication satellites. false = 2000 × vanilla, as before. |
| `[CommSats] BuildCost` | 25000000 | Total build cost of one unit (module or satellite facility). |
| `[CommSats] Capacity` | 25000 | People one unit serves. |
| `[CommSats] IncomePerHumanPerMonth` | 100 | Monthly income per person served. |
| `[CommSats] MarketSize` | 100000000 | People served at the full price, per company and body. Income stops growing at 5× this. |
| `[CommSats] UpkeepPerDay` | 40000 | Upkeep of one unit in orbit. |
| `[Facilities] BuildTotals` | probes and space telescopes at 500000000 | `id: dollars, ...` Total build cost of a facility or module instead of MoneyScale × vanilla. |
| `[PPP] Enabled` | true | Divide the player's money costs by its company's factor. |
| `[PPP] Factors` | `Roscosmos: 1.75, CNSA: 1.35, ESA: 1.1` | `company: factor, ...` Companies not listed pay full price. |
| `[Research] Enabled` | true | Per-company research cost, speed and lab size. false = one fee, vanilla speed and labs. |
| `[Research] CostPerYear` | `NASA: 5.7, Roscosmos: 2.25, CNSA: 2.1, ESA: 1.7, Solex: 0.95` | Billions a year while researching. Keep `[Funding]` in step. |
| `[Research] Efficiency` | `NASA: 1, Solex: 5, CNSA: 1.1, ESA: 0.85, Roscosmos: 0.5` | Research output per dollar; only the ratios matter. With `CostPerYear` it gives the research speed and the lab size. |
| `[Research] ReferenceCompany` | Solex | The company with the game's own research speed and lab size. |
| `[Research] LabPoints` | `build_lab: 3, module_station_lab: 1` | Which facilities are labs, and the points used to price their upkeep. |
| `[Research] ReferencePointsPerHour` | 57 | The game's starting research speed without labs: the reference company's own points. |
| `[Research] RemoveStartingLabs` | true | New games: nobody starts with a laboratory. |
| `ResearchCostPerMonth` | 80000000 | Research fee of a company without a `[Research] CostPerYear` entry. |
| `[CompanyScreen] Enabled` | true | Replace the trait lists on the new-game screen. |
| `[CompanyScreen] <company>` | see the config | Extra trait lines for the company, separated by `\|`. |
| `[Market] Enabled` | true | World-scale market on Earth. false = vanilla offers and prices. |
| `[Market] WorldTonnesPerYear` | see "World market" | `resource id: tonnes a year, ...` Resources not listed keep the vanilla market. |
| `[Market] OfferShare` | 0.01 | Largest World Government offer, as a share of a year of world production. |
| `[Market] DepthShare` | 0.1 | Trade size, as a share of a year of world production, that moves the price halfway to the offer price (× the resource's multiplier). |
| `[Market] RevertHalfLifeDays` | 180 | Days for a price on Earth to come back halfway to its base price. 0 = never. |
| `[Market] NoSupply` | `id_resource_hel3` | Resources the World Government buys but does not supply. |
| `[Market] GovernmentMoney` | 1e13 | Floor of the World Government's money. |
| `[Funding] Enabled` | true | Pay the player's company its yearly budget. |
| `[Funding] Scale` | 1 | Multiplies every funding amount. |
| `[Funding] <company id>` (`NASA` or `id_company_NASA`) | see table | `year: billions a year, year: billions a year, ...` Empty = no funding. |

## UI fixes included

- **Contract rewards** are stored as 32-bit integers, which would overflow above $2.1B. They are scaled
  at payout and in both contract windows instead.
- **Build costs** use the game's short format ("$40M") instead of a raw number.
- **Negative amounts** (a monthly deficit) are abbreviated like positive ones. The game printed them in
  full through a 32-bit integer, which overflowed below −$2.1B.
- **Income rows in the balance tooltip** (funding, communication satellites, colonists, other) use the
  short format ("$1.52B") like the expense rows. The game printed them as raw integers.
- **Market offers** show the price per unit in the short format ("20M") instead of a raw integer
  (postfix on `OfferUIRow.SetData`), and amounts of 100,000 t or more in the same format ("18.8M").
- **Diagnostics:** the monthly balance breakdown is written to `LogOutput.log` (at most once a minute),
  and every value changed is listed in `BepInEx\RealisticEconomy_changes.txt`.

## Known limitations

- **The per-flight fee is only in tooltips** (rocket tooltips and the planner's fuel tooltip), not in the
  planner's cost rows. It is charged at launch and logged.
- **A fee might be charged twice** if a save is loaded while a rocket is mid-launch (not verified).

## How it works (technical)

**Value scaling.** Values are set in memory every few seconds, never in the game files.

- **Absolute targets.** Build costs are always computed as target minus current materials, so re-applying
  is harmless.
- **Timing.** Scaling runs in an `ObjectInfoManager.Update` postfix at the lowest priority, so it runs
  after Teddit, which re-applies its YAML on every load.
- **Vanilla values.** Vanilla build values and vanilla prices are compiled in (`src\VanillaValues.cs`,
  generated from Teddit's vanilla dumps), so the targets don't depend on what Teddit has already changed.

**Hooks.** Each patch is installed on its own, so one failing leaves the others working.

- `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData` prefix: starting money (×2000, or the
  funding share for a funded company).
- `CustomUpdate.LaunchVehicle.AfterLaunch` prefix: per-flight fee. Postfixes on
  `LaunchVehicleType.GetTooltipStats` and `PMTabSchedule.SetTextTooltip` show it.
- Transpilers on `Contract.GiveRewards`, `ContractWindowInfo.SetData`,
  `PopUpWindowYesNo.ForContractSetRewards` (rewards) and `ResourcePrice.ToStringTranslation` (cost text).
- Prefix on `MyExtensions.ToPostfixString(float, ...)`: negative numbers.
- Purchasing power has no hook: the periodic scaling pass writes the reduced values (build money, upkeep)
  for the played company, and `Econ.LaunchFee` divides the fee. The same pass writes the research fee and the
  laboratory sizes. A value is written again when its target changes (another company played).
- Company screen: postfix on `CorporationSelectUI.SetSelectedCorporation` sets the trait text.
- World market: prefix on `AI.CompanyBehaviour.TriggerPriceChanges` (World Government only) writes the
  "last fulfilled amount" the vanilla code sizes offers from, refills the stock and the money, and applies
  the reversion; prefix and postfix on `MarketOfferManager.OfferOnOnPartComplete` replace the price change
  of a trade on Earth.
- Research speed: postfix on `ResearchManager.GetResearchPointPerHour` (the lab points are taken out before
  the factor and added back). Starting labs are removed from the start save in the same prefix as the
  starting money.
- Funding: postfix on `ObjectInfoManager.CalculateMaintenanceCostsAndIncomePerDay` adds it to the income the
  daily settlement (`EconomySystem.OnEachDayChange`) pays, so it arrives before the costs are charged.
  Postfixes on `UIManager.UpdateUpkeepAndIncome` and `UpdateUpkeepAndIncomeTooltip` put it in the monthly
  balance and give it its own tooltip row.

**Build.** `src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
