# Realistic Economy

A BepInEx 5 plugin for Solar Expanse.

- **Goods** cost what they cost in reality.
- **Rockets** cost what real rockets cost.
- **The rest of the economy** is rescaled by the same factor, so the game stays as hard as vanilla.

Its folder is also a Teddit data mod (`teddit.json`; what the data changes and why: `DATA.md`). That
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
   below). These are set in this plugin's `resources.yaml`.
2. **Rockets at real prices.** A Sparrow (Atlas V 401 class) costs $75M, a Falcon 9 $50M to build plus
   $15M per reflight. These are the prices of an efficient builder; everyone starts at four times that
   (see "Who pays the listed price" below).
3. **x = MoneyScale = 2000.** That is how much more a Sparrow launch cost per tonne than in vanilla when
   the Sparrow was priced at $40M ($2,050 → $4.0M per tonne). The Sparrow is $75M now (x3,660) and the
   user kept x at 2000: only the Sparrow got dearer, nothing else moved.
4. **Everything else that costs or earns money is multiplied by 2000**, so your starting money buys
   roughly half as many Sparrow launches as in vanilla (about 130 instead of 250).

At ×2000 many values land on realistic figures:

- facility upkeep: about $7M a year;
- HQ: about $73M a year;
- starting money (World Government): $200B.

Some amounts are set in real dollars instead: research (each company's R&D budget), funding and the starting money
of the five funded companies (one month of funding), satellites, colonist income, the price of a person, and probes
and space telescopes. See the table under "What is multiplied by 2000" and the sections it points to.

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
| Humans | 200 | **5,000** per person | set by this plugin (`HumanPrice`): the cost of recruiting crew or colonists, see "Colonist income" |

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
| Sparrow | $75M | — | $112k (280 t) | 7.5M | 2,050 | x3,660 | 0.15 % |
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
propellant, Launch Rules `AiCampaignLaunchers`) and pay one fee: $36M, or $24k/t.

"auto" means MoneyScale × vanilla build cost. Vanilla $/t counts the hardware of expendables and only the
fuel of reusables.

How these were set:

- **Sparrow and Hawk:** Western expendable prices from one family. The Hawk is the Atlas V 551, about
  $150M. The Sparrow is $75M: $7.5M per tonne against the Hawk's $6M, since a smaller rocket costs more
  per tonne (the user's choice; rejected: $60M, the Hawk's cost per tonne, and $110M, the Atlas V 401's
  own price). It was $40M, taken from Soyuz-2 ($35–80M). That was the wrong base: Roscosmos already gets
  its cheap rockets from Improved Stack Assembly and purchasing power, so a Soyuz price as the base
  counted the Russian discount twice. Roscosmos now pays $86M for a Sparrow and CNSA $111M (see
  "Purchasing power").
- **Falcon:** Falcon 9 costs about $50M to build. A reflight costs about $15M: a new upper stage,
  refurbishment and recovery. Reused, it is about 10× cheaper per tonne than the Sparrow.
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
| Without Improved Stack Assembly (NASA and ESA at the start) | $300M | $600M | $200M | $360M | $48M | $672M |
| With it (Roscosmos and CNSA at the start) | $150M | $300M | $100M | $180M | $24M | $336M |
| Solex without it | $150M | $300M | $100M | $180M | $24M | $336M |
| Solex with it (as at the start) | **$75M** | $150M | **$50M** | $90M | $12M | $168M |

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
| Contract money rewards | $15k – $1.5B | $30M – $3T (÷ the purchasing-power factor) |
| Facility upkeep (typical) | $10/day | $20,000/day (about $7M a year) |
| HQ upkeep | $100/day | $200,000/day |
| Research | $300/day | not scaled: each company's real R&D budget, see "Research" |
| Colonist income | $0.50 per person per day | not scaled: tourists, then residents, see "Colonist income" |
| Commsat income | income curve | not scaled: real Starlink figures, see below |
| Observation, navigation, data centres | none (new) | not scaled: real figures, see "Service satellites" |
| Price of humans | $200 | not scaled: $5,000, the cost of recruiting one person |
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
| Market | curve up to 1 million people | full price up to **50 million people**, ceiling of $12.5B a month at 250 million | Analysts put satellite broadband at 50–200 million subscribers. It was 100 million; the user halved it, because communication satellites dwarfed every other income. |
| Upkeep | $0 | **$40,000 a day** ($14.6M a year) | Satellites last about 5 years: replacing them and their launch is about $8M a year. Ground stations, network and support are about $6.6M a year. |

A full unit earns $30M a year for $14.6M of upkeep. With a Falcon reflight ($15M) on top of the $25M build,
it pays for itself in about 2.6 years. A unit with nobody to serve only costs upkeep.

Around Earth every unit earns the full price up to 2,000 units ($30.8B a year after upkeep). After that each
earns less, and from about 4,750 units ($120B a year, $50.7B after upkeep) one more earns less than its upkeep.
Halving the market (it was 100 million people) halved these totals and left a unit's own economics unchanged.

How the game uses these (unchanged game logic):

- Satellites serve the body their orbit belongs to. Each company's capacity first covers its own people there.
  Spare capacity then covers other companies' people who have no coverage, and the company with the spare
  capacity is paid for them.
- **Around Earth the customers are the World Government's population.** The daily coverage pass
  (`ObjectInfo.UpdateCommSatsDistribution`) loops over every company's data on the body with no exception
  for the World Government, and counts each one's human stock there. Checked in a save: the World Government
  holds its humans as a normal stock on Earth, and its life-support flag, which would zero the count, is off
  (the life-support update skips every company but the player). this plugin's Teddit data raises that stock from 8 million to 8 billion in new games
  (`starting_resources.yaml`), so the market size, not the population, is the limit.
- All of a company's satellites around one body are paid together, by people served. The income curve is
  linear up to the market size, so every unit earns the same until then.
- People with coverage grow up to 10 % faster (vanilla value, unchanged). Only the player's population grows.
- Off Earth subscribers alone only pay where 25,000 people live: $100 a month is small next to colonist income
  ($35 to $35,000 per person per day, see "Colonist income"). Around planets and large moons units also earn relay fees, so a few pay even
  where nobody lives (see "Service satellites", `[SatelliteMarkets]`).

The satellites come as a cargo module (`module_commsat`, defined by this plugin's Teddit data) that is built on the
ground and deployed on delivery to an orbit; the satellite facility can still be built in orbit directly.
Both cost the same. Solex starts new games with 2 units in Earth orbit (`facility_placements.yaml`).

A satellite registers its capacity with its body when it is loaded or placed. Both can happen before the
periodic scaling pass on the first load after launching the game, so a prefix on
`CommSatFacility.OnAfterLoadState` and `set_Enabled` sets the descriptor first.

## Service satellites: observation, navigation, orbital data centres (`src\ServiceSats.cs`)

Three more kinds of satellite earn money around Earth (the user's request: an Earth-observation satellite with
the space telescope, a smaller navigation market, and data centres that fill an Eagle launch). Each unit is one
full launch of one rocket, so every rocket has a job: navigation 10 t (Sparrow), observation 25 t (Hawk, like
the 25 t space telescope), communication 20 t (Falcon), data centre 300 t (Eagle). The modules and research
are in this plugin's Teddit data; prices, upkeep and income are here, in real dollars like communication satellites.

| Kind (config section) | One unit | Build | Upkeep a year | First unit earns | Ceiling | Best fleet |
|---|---|---|---|---|---|---|
| Navigation (`[NavigationSats]`) | ~2 medium-orbit satellites with their stage | $200M | $40M | $200M | $1.5B | ~12 units (24 satellites), $1.2B a year |
| Observation (`[ObservationSats]`) | a KH-11-class imaging satellite | $750M | $150M | $500M | $2.5B | ~6 units, $1.75B a year |
| Data centre (`[DataCenters]`) | ~10 MW of AI computing | $500M | $118M | $200M | $200B | ~530 units, $82B a year ($20B after upkeep) |

**Income model.** All of a company's units of one kind around one body are paid together, and each earns less
than the one before: income(n) = ceiling × (1 − e^(−n × first / ceiling)). A unit is worth adding while the
next one earns more than its upkeep, up to n = (ceiling / first) × ln(first / upkeep): the "best fleet"
column (the Earth figures). Income is divided by the company's purchasing-power factor. The game has no income
for a plain facility, so a postfix on `Facility.GetFinalIncomePerDay` pays it; the balance tooltip adds it to
the "Satellites" income row, with the communication satellites (see "UI fixes included").

**Every large body is a market (`[SatelliteMarkets]`, the user's decision).** Satellites earn around Earth and
around every body at least 400 km in radius: the planets, the large moons and the round mid-size moons (Tethys,
531 km, and up). Asteroids and small moons (Phobos, Deimos, Enceladus, Mimas...) have no market: units there
cost upkeep and earn nothing. The market around a body is tied to its population, with one rule for all bodies:

- ceiling = (3 + people ÷ 2,000) × first ÷ ln(first ÷ upkeep), capped at the kind's `MaxIncomePerYear`. With
  this ceiling the best fleet is exactly 3 units plus one per 2,000 people. "People" = everyone living on the
  body and in its orbit, every company's. Earth's 8 billion put it at the cap, so Earth is unchanged.
- **With nobody there, 3 units of each kind pay.** The customers are the agencies and companies exploring the
  body, paying from Earth for relay, navigation, mapping and computing, as NASA pays for lunar relay and
  navigation today (its Near Space Network contract with Intuitive Machines is worth up to $4.8B over 10 years;
  ESA's Moonlight plans 4–5 satellites around the Moon).
- **Communication satellites** keep the game's subscriber income everywhere (25,000 subscribers a unit). Away from
  Earth they also earn relay fees on the same model (`[CommSats] RelayFirstUnitIncomePerYear` $30M, the income
  of a full unit around Earth; `RelayMaxIncomePerYear` $1.5B), paid in the communication-satellite income. Around
  Earth, subscribers are the market and no relay fee is paid. A postfix on `CommSatFacility.GetFinalIncomePerDay`
  adds it.

Around one body, before purchasing power and before the trip there (transport can cost more than the satellite):

| Kind | Nobody | 1,000 people | 10,000 | 100,000 | First unit with nobody there: net a year, payback on its build |
|---|---|---|---|---|---|
| Navigation | 3 pairs, $0.18B net | 3, $0.21B | 8, $0.48B | 12 (cap), $0.72B | $115M, 1.7 years |
| Observation | 3, $0.42B net | 3, $0.49B | 6 (cap), $0.85B | 6, $0.85B | $262M, 2.9 years |
| Data centre | 3, $0.11B net | 3, $0.13B | 8, $0.30B | 53, $1.98B | $65M, 7.6 years |
| Communication relay | 3, $0.02B net | 3, $0.02B | 8, $0.05B | 35, $0.24B | $12M, 2.1 years (plus subscribers) |

Fully served, each extra person at a body is worth about $122k a year of satellite profit to a company
(navigation $30k, observation $70k, data centres $19k, relay $3k), on top of what the colonist pays (about
$13k a year in a large colony, much more in a small one: "Colonist income"). Each company has its own market around a body, as around Earth. Data centres pay back slowly
everywhere: their thin margin is the user's earlier decision. Raise `PeoplePerExtraUnit` to make colonies
matter less, lower it to make them matter more.

**Starting satellites.** The agencies start with their countries' navigation and observation satellites of
January 2020 (this plugin's Teddit data, `facility_placements.yaml`, which has the counts and their sources). With the
defaults above, after purchasing power:

| Company | Navigation pairs | Observation units | Income a year | Upkeep a year | Net | Share of funding |
|---|---|---|---|---|---|---|
| NASA | 15 (GPS) | 4 | $2.67B | $1.20B | $1.47B | 9 % |
| ESA | 11 (Galileo) | 2 | $1.80B | $0.67B | $1.12B | 28 % |
| CNSA | 14 (BeiDou-3) | 3 | $1.77B | $0.75B | $1.02B | 19 % |
| Roscosmos | 12 (GLONASS) | 1 | $0.94B | $0.36B | $0.58B | 13 % |
| Solex | 0 (2 communication units) | 0 | $0.06B | $0.03B | $0.03B | 1 % |

This income stands for money outside the space budgets of the funding table (defence, intelligence, the EU's
Galileo and Copernicus programmes), which is why it adds to funding instead of replacing part of it. GPS and
BeiDou are above the best fleet of about 12 pairs: their spares earn less than their upkeep and can be scrapped.

**Tooltips say at a glance what the next satellite earns here** (the user's request: a long paragraph with
Earth-only figures was too hard to read). A postfix on `FacilityBaseDescriptor.GetFacilityStats` adds three rows
to every satellite's tooltip and info window (module and orbit facility), for the place shown: the orbit hovered,
or the orbit of the body the player builds on (Earth for research links):

| Row | Example |
|---|---|
| Around Luna | you have 2, worth having 3 |
| Next unit earns | $26.6M a year |
| After its upkeep | +$12.0M a year (green), or −$3M a year: not worth it (red) |

- Observation, navigation, data centres: the market curve of this body (its people) and the units the company
  already has there. A body too small for a market says so in red ("no market (too small): earns nothing").
- Communication satellites: the subscribers the next unit adds (around Earth always a full unit; elsewhere the
  people there not yet covered by anyone, up to a unit's capacity) on the game's income curve, plus the relay fee
  away from Earth; "worth having" only around Earth.
- All amounts are after the company's purchasing-power factor. Upkeep itself is the Upkeep Tooltips mod's row.
- **One market per body.** A body has several orbit objects (Earth has dozens). All of them share the body's
  market (the user's decision): the units are counted over every orbit of the body, the people are those on the
  body and in all its orbits, and each stack earns its share of the body's income. Before, every orbit was its own
  market, so satellites spread over two Earth orbits each got a fresh "3 worth having" ceiling. Applies to
  observation, navigation, data centres and relay fees; communication subscribers already follow the game's
  per-body coverage. The tooltip rows show the body's total. (A first tooltip version read only the first orbit
  found, usually an empty one, and showed "you have 0".)

The description (`FacilityBaseDescriptor.Description` postfix) keeps only a short rule: where they earn, that
each extra unit earns less, and how many pay where nobody lives. Space telescope: no income; each studies one
body at a time, so more only help to observe several targets.

**Module link repair.** A module deploys the facility named in its `facilityOrModuleToInstall`. Teddit resolves
that name when it creates the module, so a module listed before its (also new) facility would deploy nothing
(the build list then shows it with the plain module badge instead of the orbital-facility one). Realistic
Rockets lists the facilities first; the plugin also sets a missing link itself and logs
`<kind>: <module> had no facility to install; linked to <facility>.`

**Where the numbers come from** (estimates; the config descriptions carry the same reasoning):

- **Navigation:** a Soyuz-Fregat carries two Galileo satellites (about 0.7 t and $45M each); a GPS III is about
  4 t and $500M. Two satellites plus the stage to medium orbit fit 10 t to low orbit. Navigation is paid by
  governments, not users: GPS costs the US about $1.5–2B a year, Galileo the EU about €1.2B. Upkeep: the pair
  and its Sparrow replaced every 12 years (about $23M a year) plus the control segment (about $17M). With these
  numbers the best constellation is 24 satellites, the size of a real one.
- **Observation:** the KH-11 reconnaissance satellites are 17–20 t, carry a Hubble-sized 2.4 m mirror and flew
  on the Delta IV Heavy; unit estimates start at $0.6–0.7B. The commercial Earth-observation market was about
  $5.4B in 2024, mostly defence, and the US intelligence contract with Maxar alone is worth up to $3.24B over
  10 years. Upkeep: replacement every 10 years with its Hawk (about $90M a year) plus ground stations and image
  analysts (about $60M).
- **Data centres:** 300 t carries about 10 MW of computing with its solar arrays and radiators (30 t per MW; the
  EU's ASCEND study had 40 t per MW, Starcloud's first satellite far more). Computing hardware costs about $30M
  per MW, power, radiators and bus about $20M. An H100-class GPU rents for about $2 an hour and draws about 1 kW
  with its share of the facility: about $20M per MW a year. AI chips are outclassed within about 3 years (a new
  generation every year or two), hence $100M a year to replace the computing hardware, plus $7M to relaunch and
  $11M of operations: $118M, about 60 % of what a unit earns. The ceiling is the AI compute market, hundreds of
  billions a year by the late 2020s.
- **Data centres, the user's rebalance:** first ×10 the market (ceiling $20B → $200B) with a worse margin
  (upkeep $75M → $118M: 5-year hardware life → 3). A first unit's margin falls from 62 % to 41 % and its
  payback from 4.2 to 6.3 years; the best fleet grows from about 100 to 530 units, its income from $12.5B to
  $82B a year and its profit from $5.2B to $20B (a 24 % margin instead of 41 %). That is the largest income in
  the game after communication satellites ($51B at best), and about 9× Solex's funding, but it takes about $275B
  of data centres and 530 Eagle launches to get there.

**Balance.** Payback of a first unit, Solex prices, launch included: navigation about 2 years, observation 3,
data centre 6. Agencies without Improved Stack Assembly pay 4× for the rocket, so a navigation pair on a
$300M Sparrow takes about 3.5 years. AI companies do not build them (the AI only builds for contracts).

## Colonist income (`[Colonists]`, `src\Colonists.cs`)

The game pays each company, every day and at each location (a body's surface or its orbit), people housed ×
the location's multiplier (0 on Earth, 1 elsewhere) × a flat rate. People housed = the company's people there,
up to its habitat places. Vanilla's rate was $0.50 a person a day, and MoneyScale made it a flat $1,000.

The flat rate is replaced (the user's design) by two parts:

- **Tourists.** The first people at a location are visitors paying for the experience: **$35,000 a person a
  day**. That is what NASA charged in 2019 for a private stay on the ISS, without the ride; the game charges the
  launch separately. Few people can pay that, so tourism at one location levels off at **$5B a year** per company:
  tourism a year = 5B × (1 − e^(−N × 35,000 × 365.25 / 5B)). It bends at about 400 people.
- **Residents.** Every person also pays **$35 a day**: 2020 US rent, utilities, food and other consumables per
  person (BLS Consumer Expenditure Survey: about $31k a year per household of 2.5 people). This is what a person
  earns in a large colony.

| People at the location | Per person a day | Total a year |
|---|---|---|
| 1 | $34,990 | $12.8M |
| 10 | $34,600 | $126M |
| 100 | $30,900 | $1.13B |
| 1,000 | $12,700 | $4.6B |
| 10,000 | $1,400 | $5.1B |
| 100,000 | $171 | $6.3B |
| 1,000,000 | $49 | $17.8B |

Both parts are divided by the company's purchasing-power factor. Earth's surface still earns nothing. The AI
companies follow the same rule. Jobs play no part: an employment effect was considered and dropped (the user's
decision). Large colonies are meant to live in cities, whose upkeep per person is lower than a Habitat's; a
research also cuts upkeep by 20 %.

**The price of a person** is only the cost of recruiting them: **$5,000** (`[General] HumanPrice`; an average US
hire cost about $4,700 in 2022). It was MoneyScale × vanilla ($400,000) while each person earned a flat $1,000 a
day. Training and transport are paid elsewhere.

The log has one line per company and location whenever the number of people housed there changes ("Colonist
income: NASA at MOON (...): 12 people housed earn ..."), with the location's multiplier.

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
- **Incomes reduced too:** communication-satellite income and colonist income are divided by the same factor
  (the user's decision). A company's constellation serves its own country first, and its colonists are its
  own nationals: a subscriber in Russia or China pays less in dollars than one in the United States. So a
  full satellite unit earns $30M a year for NASA and Solex, $27.3M for ESA, $22.2M for CNSA and $17.1M for
  Roscosmos. Its upkeep is divided as well, so the margin stays the same share of income (about 51 %); before
  this, the cheaper upkeep alone made a unit earn Roscosmos more than Solex.
- **Contract rewards and the other satellites are reduced too** (the user's decision, after the incomes
  above): an agency's contracts are paid at home prices, and observation and navigation satellites and
  orbital data centres sell to their own country first (see "Service satellites"). A $300M reward pays
  Roscosmos $171M. The reward is divided at payout and in both contract windows, where it is scaled anyway.
- **Not changed:** funding and sales on the market.
- A Sparrow for Roscosmos with Improved Stack Assembly: $150M ÷ 1.75 = $86M. A $500M probe: $286M.
- The prices, upkeep and incomes shown in the game are the reduced ones.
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
  costs, contract rewards and satellite and colonist income ("−43 %" for Roscosmos's 1.75).
- **Research line:** the yearly fee, the speed, the efficiency per dollar and the laboratory size and upkeep,
  each as a percentage of Solex's (the reference company).
- **Lines written in the config, one entry per company:** what the other mods give it: Solex's −50 % build
  cost and time (Realistic Spacecraft), starting research (Realistic Techs), starting Vehicle Assemblies,
  stations and satellites (this plugin's Teddit data). **These lines are text: edit them when those mods change.**

Every modifier is shown as a percentage, and the list is kept short: the screen has room for a few lines.

The Debug Agency keeps the text its own plugin gives it.

## Build costs (facilities, ships, ship parts)

**Total cost = 2000 × the vanilla cost** (vanilla materials at vanilla prices). The materials, which now
follow realistic recipes from this plugin's Teddit data, are paid at real market prices. Everything else is a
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

The three ships this plugin's Teddit data adds have no vanilla cost, so they are assigned one on the same scale
(`tools\gen_recipes.py`, compiled into `src\VanillaValues.cs`): a capsule above the Centaur stage ($24M) and
well under Stratos ($168M), the robotic lander at a Centaur plus its aeroshell lander, and the crewed lander
at three capsules. A Soyuz spacecraft cost about $50M and the real crewed landers cost far more; like
the other ships these are reference prices, which only Solex with Improved Stack Assembly pays (others pay
2 to 4 times as much).

**Ship variants** (Realistic Holds: the Liner, Tanker, Freighter and, for the big ships, Bulker of each ship, new IDs
ending in `_liner`, `_tanker`, `_freighter`, `_bulker`) cost their base ship's value × their dry mass ÷ the base ship's
(the user's suggested rule, 2026-12-13): a Stratos Liner (170 t dry against the Mixed Stratos' 134 t; its habitat shell since 2026-12-16) is $213M, a
Stratos Tanker (122 t) $153M, a Stratos Bulker (121 t) $152M.
The values come from `tools/ship_variants.py` and are listed in `tools\gen_recipes.py`; they were added to
`src\VanillaValues.cs` by hand with the generator's output, as the generator needs a vanilla dump. Their materials
are their base ship's recipe × the same ratio (Realistic Spacecraft's `spacecraft.yaml`); their build time is the base
ship's.

Even at real prices, raw materials are a small share of what hardware costs, as in reality.

**Ships made of parts:** a ship's price is its hull plus its parts. The parts get their own ×2000 rule, so
custom designs are priced consistently, and the hull carries the rest of the ship's money cost.

**Placeholder entries** with absurd vanilla amounts (1e23 helium-3 and similar) are left alone.

## Ship recipes (`[ShipRecipes]`, `src\Production.cs`; from Realistic Spacecraft)

Teddit can't edit the price of ships built from a hull. In this game the hull carries a ship's whole
recipe (its parts cost nothing), so the plugin writes each ship's recipe onto its hull. If a part has a cost
of its own, that is subtracted.

**Rule:** about 2× dry mass, the typical aerospace buy-to-fly ratio, split by what the ship is really made
of. Vanilla often asked many times more; Iris, for example, needed 20 t of steel for a 0.9 t stage.

| Ship | Vanilla | Now |
|---|---|---|
| Iris | steel 20 | metal 1.2, alloy 0.3, chips 0.1, rare metal 0.05 |
| Stratos | steel 120, rare metal 20, plastic 20 | steel 220, alloy 20, glass 15 (heat-shield tiles), chips 5, rare metal 5, plastic 5 |
| Selene | steel 30, chips 5 | metal 5, silicon 2, glass 1, chips 1, rare metal 1, plastic 1 |
| Metis | steel 3 | metal 1, silicon 0.4, chips 0.3, glass 0.2, rare metal 0.1 |
| Hermes | steel 100, rare metal 40, chips 25, uranium 10 | metal 120, steel 40, alloy 30, plastic 20, chips 10, rare metal 10, uranium 5, glass 5 |
| Hecate | steel 100, chips 40, uranium 10 | metal 100, steel 60, alloy 40, rare metal 15, chips 10, plastic 10, uranium 8 |
| Prometheus | steel 100, uranium 50, rare metal 30 | metal 250, steel 50, alloy 40, plastic 30, chips 10, uranium 5, glass 5 |
| Hephaistos | steel 100, chips 25, uranium 50 | metal 300, steel 80, alloy 80, plastic 40, rare metal 20, uranium 15, chips 15, glass 10 |
| Ariane | steel 150, alloy 50, uranium 100, chips 40 | metal 400, steel 200, alloy 150, plastic 50, rare metal 40, uranium 40, chips 20 |
| Cronos | steel 400, plastic 400, uranium 200 | steel 1,800, metal 600, alloy 300, plastic 100, uranium 100, rare metal 50, chips 30 |
| Nike / Sirius / Zeus | alloy, plastic, chips + 50–400 t helium-3 | metal, alloy, steel, rare metal (superconducting magnets), plastic, chips, glass; no helium-3 |
| Atlas | steel 4,000, alloy 1,000, chips 200, helium-3 500 | the same without the helium-3 |
| Solar sails | 140–300 t of plastic, metal or rare metal | 2–28 t, mostly polymer film |

**Helium-3 is removed** from every part and hull recipe (config `StripFromParts`). It is fusion fuel, not a
building material, and at its new price it would add billions to fusion ships.

The money part of the price is added by Realistic Economy: total = 2000 × vanilla cost × its
`VehicleBuildCostScale` (4), before the build discounts of "Build rules" below.

## Build rules (`[Production]`, `src\BuildRules.cs`; from Realistic Spacecraft)

Moved here from Realistic Spacecraft (the user's decision): price, materials, build time and per-flight fees
of the vehicle build rule now live in one plugin. Materials and times are set in the same update pass, before
the money values, so the money part always follows the final materials.


The user's rule, in three parts. The code is in `src\BuildRules.cs`; the price half of part 1 is in
Realistic Economy (`VehicleBuildCostScale`).

1. **Every launch vehicle and spacecraft takes 4 × longer and costs 4 × more to build**, in money and in
   materials (`[Production] BuildTimeScale` and `BuildMaterialScale`). Sparrow 50 → 200 days, Falcon
   90 → 360, Hawk 180 → 720, Eagle 110 → 440, Stratos 180 → 720, Centaur 60 → 240. Spacecraft parts are
   slower too, so a ship built from a hull (hull time + parts time) and a custom design both come out at
   4 ×. A Sparrow needs 160 t of metal instead of 40, a Stratos 880 t of steel instead of 220.
   **Space modules follow the same rule for build time only** (`ModuleBuildRules`, see "Space modules"
   below): their price and materials are not scaled.
2. **Improved Stack Assembly halves the build cost and doubles the build speed** of every launch vehicle
   and spacecraft (`ResearchBuildBonus`). Vanilla: −20 % cost, launch vehicles only.
3. **Solex pays half and builds twice as fast again** (`CompanyBuildBonus`), with or without the research.

| Builder | Cost | Build time |
|---|---|---|
| Without Improved Stack Assembly (NASA and ESA at the start) | × 4 | × 4 |
| With it (Roscosmos and CNSA at the start) | × 2 | × 2 |
| Solex without it | × 2 | × 2 |
| Solex with it (as at the start) | × 1 | × 1 |

So the real-world prices in Realistic Economy and the base build times are what an efficient builder
with an efficient production line gets: SpaceX builds a Falcon 9 booster in about a month and an upper
stage every few days, while an Ariane 5, an Atlas V or an SLS core takes one to several years.

### Base build times

The base time is Solex's with Improved Stack Assembly; NASA and ESA at the start wait 4 ×, Roscosmos and
CNSA 2 ×. Each was chosen so that both ends match real programmes. The reasoning for every value, and the
facilities (which every company builds in the same time), is in `DATA.md`, "Build times".

| Vehicle | Vanilla | Base | NASA (× 4) | Real |
|---|---|---|---|---|
| Sparrow, Falcon, Eagle, Stratos, Centaur | 50, 90, 110, 180, 150 | 50, 90, 110, 180, 60 | | unchanged (Centaur since its creation) |
| Hawk | 120 | **180** | 2 years | Atlas V 551 / Delta IV Heavy; × 2 = 1 year, Long March 5, Angara A5 |
| Condor; Pelican, Magpie, Teratorn | 160; 140, 180, 360 | **240; 240, 360, 540** | | size, first reactor core |
| Iris | 30 | **60** | 240 days | Fregat |
| Hestia | 90 | **180** | 2 years | new Crew Dragon about 6 months; Soyuz MS about a year (× 2) |
| Perseus | 90 | **270** | 3 years | InSight, Perseverance |
| Artemis | 240 | **360** | 4 years | Altair / HLS-class landers |
| Selene | 60 | **240** | 2.6 years | Gateway's 60 kW power module took 5+ years |
| Metis | 30 | **240** | 2.6 years | Dawn about 3 years |
| Hecate, Prometheus | 220, 180 | **365** | 4 years | reactor fabrication |
| Hermes, Hephaistos | 280, 180 | **450** | 5 years | |
| Ariane, Cronos | 180, 180 | **540, 720** | 6-8 years | grows with mass (500 t, 1,500 t) |
| Nike, Sirius, Zeus | 185, 180, 180 | **540, 630, 720** | | grows with mass; vanilla built the 1,500 t Zeus faster than the 600 t Nike |
| Asteroid puller | 360 | **1,080** | | 5,500 t |
| Sails, interstellar ships | | unchanged | | |

**Ships built from a hull ignore `timeToBuildInDays`.** Every predefined ship except Centaur and the three
new landers has a completed hull design, and the game takes its build time from the hull (`buildTimeBase` +
the parts' `buildTime`). Teddit writes only the plain field, so those ships' times are set by this plugin
(`[Production] ShipBuildDays`, logged as "... build time: N days before bonuses (hull a -> b)"). The new
landers (Teddit clones of Centaur, no hull) and the launch vehicles take theirs from the YAML.

### Space modules

Station modules, crew compartments, the Probe, the Space Telescope, the satellite batches, mobile habitats
and mining modules are aerospace hardware like the vehicles, so they follow the same build-time rule
(`ModuleBuildRules`): × 4, halved by Improved Stack Assembly, halved again for Solex. This plugin's
`facilities.yaml` holds the base times (a station habitat module 135 days: Solex with the research 135,
NASA and ESA 540). Exceptions (`ModuleExceptions`): Construction Equipment (a site kit of cranes and
excavators, 30 days for everyone), the contract's nuclear device and the asteroid engine.

Types nobody builds keep their vanilla time and materials (`BuildRules.IsPlaceholder`): the kinetic launchers'
stand-in rockets and hulls (`id_LV_launch_*_Fake`, `SpacecraftFake*`), the cheat types, the hidden Eagle twin of
cyclical missions (`id_Rocket_ForCycleMision`) and the asteroid engine's stand-in ship.

- **Build time only.** Module prices and materials are not multiplied; the economy keeps them as they were.
- **The ×4** is written into the module's `timeToBuildInDays` like the vehicles' (logged per module).
- **The research and Solex bonuses** are applied in the same `GetBonus` postfix as the company bonus. A
  research bonus can name all launch vehicles, all spacecraft, all facilities (ground ones included) or a
  list of IDs; a list of 30 modules would fill the research tooltip, so instead a company that holds the
  research's build unlocks (the ones it grants for vehicles) gets the same time percent on modules. The
  build menu and the construction timers read the same `GetBonus`, so both show the right time.
- Modules already in production keep their progress; the rest takes the new time.

**How it works:**

- **Build time** is written into the data (`timeToBuildInDays`, the hull's `buildTimeBase`, each part's
  `buildTime`), after Teddit. A value is multiplied when it is not the one written last, so the Centaur's
  60 days from `spacecraft.yaml` are scaled again each time Teddit re-applies its YAML.
- **Build materials** are multiplied in memory, after Teddit, the same way: a recipe is multiplied when it
  is not the one written last. So `launch_vehicles.yaml`, `spacecraft.yaml` and `[ShipRecipes]` keep the
  real amounts (about the dry mass, "Ship recipes" above) and the factor stays one setting. The extra stands for what
  a production line consumes beyond the vehicle itself: test articles, tooling, rejected parts. Spacecraft
  parts keep their own (small) materials. Realistic Economy sets the money part so that materials + money
  is 4 × the listed total.
- **Turnaround is slower too** (the user's choice). The game computes a reusable vehicle's turnaround as
  (1 − reusability) × build time, and build-speed bonuses shorten it, as in vanilla (that is how Improved
  Reusable Rockets works). So turnaround follows the table above:

  | | Vanilla | Without the research | With it, or Solex without it | Solex with it |
  |---|---|---|---|---|
  | Falcon (reusability 0.5) | 45 days | 180 | 90 | 45 |
  | Eagle (reusability 0.1) | 99 days | 396 | 198 | 99 |

  `ScaleTurnaround = false` installs a transpiler that divides the factor back out at each of those
  places (the vehicles' timers, the planner's schedule, the rocket tooltip), so that only building is
  slower.
- **The research bonus** is set on the research itself, so its tooltip shows it. The plugin sets the vanilla
  cost bonus to 50 % and adds three unlocks next to it (cost for spacecraft, speed for launch vehicles,
  speed for spacecraft). The game registers bonuses when a research completes and when a save loads, so
  companies that already have the research are given the new ones (logged).
- **The game adds percentages up.** Improved Reusable Rockets (−25 % cost, +25 % speed on Falcon and Eagle)
  on top of Improved Stack Assembly gives −75 %, not −62.5 %. Solar-sail research (−20 %) adds the same
  way. Keep the sum for one vehicle under 100 %.
- **The company bonus** multiplies the result of the game's `BonusController.GetBonus` for build cost and
  build speed, for launch vehicles and spacecraft only. It cannot be a research-style bonus: two −50 %
  would add up to free. It applies whether Solex is the player or an AI.
- **The discounts apply to the whole price**, materials included: that is how the game applies a build-cost
  bonus. Solex with the research therefore needs the real amounts (a Sparrow: 40 t of metal).
- **The game rounds each material of a build up to whole tonnes.** A Centaur (alloy 0.6, plastic 0.3,
  chips 0.2 t for Solex with the research) takes 1 t of each when it starts. Vanilla recipes are whole tonnes,
  so vanilla never noticed that two of its own functions disagree about this. The production queue rounds the
  amounts first and then checks the stock (`ObjectInfoData.AddToProductionFromQuery`). The helper behind
  Ctrl+click (buy on the market), Shift+click (deliver) and the row's tooltip subtracts the stock first and
  rounds what is left (`UIRowRocket.GetResourcePriceAndObjectInfoForSpacecraftToConstructNotYetPay`). With
  0.6 t of chips in stock, the queue wants 1 t but the helper finds nothing missing: Ctrl+click bought nothing
  (`ok BuyOnMarket` in Player.log) and the Centaur stayed "awaiting resources" for good. A postfix
  (`QueueShortfallPatch`) recomputes the shortfall from the rounded amounts, so Ctrl+click buys up to what the
  queue checks (0.4 t short of 1 t: it buys 1 t). Each new correction is logged once ("Queued vehicle at …").
  The rounding itself is vanilla and stays: it costs at most one tonne per material per build.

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
   heavy expendable at about 0.8× the Sparrow's cost per tonne (Atlas V 551 vs a 401-class rocket).
3. **Build costs include money even when you mined the materials yourself.** That money stands for labour
   and equipment. Set `BuildCostScale` to `0` to go back to vanilla totals.
4. **Humans are cheap, colonies pay by size.** A person costs only their recruitment ($5,000); what a colony
   earns follows the number of people there ("Colonist income").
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
| `HumanPrice` | 5000 | Market price of one person, in dollars (recruitment). 0 = MoneyScale × vanilla ($400,000). |
| `[Colonists] Enabled` | true | Colonist income by location size. false = MoneyScale × vanilla, flat $1,000 a person a day. |
| `[Colonists] TouristRatePerDay` | 35000 | What the first person at a location pays a day. |
| `[Colonists] TourismMarketPerYear` | 5e9 | Ceiling of tourism income per company and location. 0 = no ceiling. |
| `[Colonists] ResidentRatePerDay` | 35 | What every person pays a day on top: US living costs. |
| `ScaleMoneyOfNextLoadedSave` | true | One-shot conversion of an old save, described above. |
| `LogLaunchFees` | true | Log each per-flight fee. |
| `FeesFollowBuildCost` | true | Fees are multiplied by `VehicleBuildCostScale` and by the company's build-cost bonuses. false = the listed fees for everyone. |
| `[LaunchVehicles] <id>` | see table | `totalBuildCost, perFlightFee`, before `VehicleBuildCostScale`. `auto` = MoneyScale × vanilla build cost. |
| `[CommSats] Enabled` | true | Real prices for communication satellites. false = 2000 × vanilla, as before. |
| `[CommSats] BuildCost` | 25000000 | Total build cost of one unit (module or satellite facility). |
| `[CommSats] Capacity` | 25000 | People one unit serves. |
| `[CommSats] IncomePerHumanPerMonth` | 100 | Monthly income per person served. |
| `[CommSats] MarketSize` | 50000000 | People served at the full price, per company and body. Income stops growing at 5× this. |
| `[CommSats] UpkeepPerDay` | 40000 | Upkeep of one unit in orbit. |
| `[ObservationSats]`, `[NavigationSats]`, `[DataCenters]` `Enabled` | true | Real prices and an income around Earth and the other `[SatelliteMarkets]` bodies for that kind ("Service satellites"). false = 2000 × the YAML values and no income. |
| same sections: `BuildCost`, `UpkeepPerDay` | see "Service satellites" | Total build cost of one unit (module or orbit facility); upkeep of one unit in orbit. |
| same sections: `FirstUnitIncomePerYear`, `MaxIncomePerYear` | see "Service satellites" | What the first unit earns a year, and the ceiling of a company's income from that kind around one body: Earth's market (0 = none). |
| `[SatelliteMarkets] Enabled` | true | Satellites earn around every body of `MinBodyRadiusKm` or more, tied to its population. false = observation, navigation and data centres around Earth only, no relay fees. |
| `[SatelliteMarkets] MinBodyRadiusKm` | 400 | Smallest body with a market. |
| `[SatelliteMarkets] UnitsWithNobody` | 3 | Units of each kind worth having where nobody lives. |
| `[SatelliteMarkets] PeoplePerExtraUnit` | 2000 | People on a body (and in its orbit) for each further unit worth having. 0 = no population effect. |
| `[CommSats] RelayFirstUnitIncomePerYear`, `RelayMaxIncomePerYear` | 30000000, 1500000000 | Relay fees of communication satellites away from Earth. |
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
| `[Funding] StartingMoneyMonths` | 1 | New games: a funded company starts with this many months of its yearly funding. 0 = MoneyScale × vanilla starting money for everyone. |
| `[Funding] <company id>` (`NASA` or `id_company_NASA`) | see table | `year: billions a year, year: billions a year, ...` Empty = no funding. |
| `[ShipRecipes] <ship id>` | `resource:tonnes`, comma-separated | Resource = id without `id_resource_`. Amounts before `BuildMaterialScale`. |
| `[ShipRecipes] StripFromParts` | resource names | Default `hel3`. |
| `[Production] BuildTimeScale` | number | Default 4. 1 = vanilla build times. See "Build rules". |
| `[Production] ModuleBuildRules` | `true`/`false` | Default true: space modules follow the build-time rule (time only). |
| `[Production] ModuleExceptions` | ids, comma-separated | Default `module_construction, module_contractitem, build_asteroid_engine_module`. |
| `[Production] ShipBuildDays` | `id:days`, comma-separated | Base build days of hull ships (the game ignores their `timeToBuildInDays`). See "Build rules". |
| `[Production] BuildMaterialScale` | number | Default 4. 1 = the recipes as written. |
| `[Production] ScaleTurnaround` | `true`/`false` | Default true: turnaround is 4 × longer too. false = turnaround keeps its vanilla length. |
| `[Production] ResearchBuildBonus` | `research:costPercent:timePercent`, comma-separated | Default `research_lv_upgr1:50:50`. |
| `[Production] CompanyBuildBonus` | `company:costFactor:timeFactor`, comma-separated | Default `Solex:0.5:0.5`. Company = its ID (`NASA`, `Solex`, ...). |

## UI fixes included

- **Contract rewards** are stored as 32-bit integers, which would overflow above $2.1B. They are scaled
  at payout and in both contract windows instead.
- **Build costs** use the game's short format ("$40M") instead of a raw number.
- **Negative amounts** (a monthly deficit) are abbreviated like positive ones. The game printed them in
  full through a 32-bit integer, which overflowed below −$2.1B.
- **Income rows in the balance tooltip** (funding, communication satellites, colonists, other) use the
  short format ("$1.52B"). The game printed them as raw integers. The game's "Other" row is split into
  "Funding" and what is left. The expense rows are reprinted in the same format with one decimal: the game
  rounds them to whole millions above $10M ("$21M" for $21.7M), so the rows did not add up.
- **One "Satellites" row on each side of the balance tooltip** (the user's request). Income: the game's
  communication-satellite row (subscribers and relay fees) plus the observation, navigation and data-centre
  income, which the game pays inside "Other". Expenses: the upkeep of every satellite the player has in any orbit
  (communication, navigation, observation, data centres, space telescopes), computed with the game's own upkeep
  method (`Facility.GetFinalUpkeepAndLicenseCost`, 30 days). Satellites are facilities, so the game counts that
  upkeep in "└ Facility": it is shown as a "└ Satellites" sub-row of "Upkeep" right after "└ Facility" and taken
  out of that row; "Upkeep" keeps the full total. (It used to be a top-level row inserted between "Upkeep" and
  its sub-rows, which made Facility/SC/LV look like a breakdown of the satellites.)
- **Market offers** show the price per unit in the short format ("20M") instead of a raw integer
  (postfix on `OfferUIRow.SetData`), and amounts of 100,000 t or more in the same format ("18.8M").
- **Upkeep in tooltips** is the separate Upkeep Tooltips mod (`plugins/UpkeepTooltips`). It reads the
  descriptors, so it shows this plugin's upkeep (MoneyScale, satellites, labs, the player's purchasing power).
- **Diagnostics:** the monthly balance breakdown is written to `LogOutput.log` (at most once a minute),
  and every value changed is listed in `BepInEx\RealisticEconomy_changes.txt`.

## Known limitations

- **The per-flight fee is only in tooltips** (rocket tooltips and the planner's fuel tooltip), not in the
  planner's cost rows. It is charged at launch and logged.
- **A fee might be charged twice** if a save is loaded while a rocket is mid-launch (not verified).

## How it works (technical)

**Patched methods keep their try/catch exits (`BepInEx\shared\LeaveFix.cs`).** HarmonyX does not write a `leave` that stands
at the edge of an exception block when it rebuilds a patched method; its own generated `leave` goes to the
instruction right after the block. In `Contract.GiveRewards`, which this plugin patches to scale rewards, the
first reward loop then ran on into the second one instead of jumping to the end, so a contract's rewards could
be handed out twice; in `OfferUIRow.SetData` only a stray log line resulted. `LeaveFix` adds a last transpiler to
every method this plugin patches that has exception handling and restores the original exits (log: "Leave fix:
N patched method(s)"). The same file is compiled into every plugin that needs it; CLAUDE.md ("Gotchas") explains it.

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
- Postfix on `Facility.GetFinalIncomePerDay` (the base method, which returns zero; the communication satellite
  overrides it): income of the service satellites, added to the "other" income. Postfix on
  `CommSatFacility.GetFinalIncomePerDay`: relay fees away from Earth. Prefix on `CommSatFacility.OnAfterLoadState`
  and `set_Enabled`: the satellite's capacity before it registers. Postfix on the
  `FacilityBaseDescriptor.Description` getter: the best-fleet paragraph of every satellite.
- Colonist income: postfix on `ObjectInfoData.CalculateMaintenanceCostAndIncome` replaces the colonist part of
  the income the game computed for one company at one location.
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
