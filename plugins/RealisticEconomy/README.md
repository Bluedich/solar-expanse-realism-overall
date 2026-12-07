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
   $15M per reflight.
3. **x = MoneyScale = 2000.** That is how much more a Sparrow launch now costs per tonne than in vanilla
   ($2,050 → $4.0M per tonne).
4. **Everything else that costs or earns money is multiplied by 2000**, so your starting money still buys
   about as many Sparrow launches as in vanilla (about 250).

At ×2000 many values land on realistic figures:

- facility upkeep: about $7M a year;
- HQ: about $73M a year;
- research: about $220M a year;
- starting money: $8–12B.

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

## Launch vehicles (real dollars)

Build cost is the TOTAL hardware cost: materials at market price plus money. Reusable rockets also pay a
per-flight fee on every launch, for refurbishment, expended parts and operations.

| Rocket | Build | Fee per flight | Propellant, full launch | $/t to orbit | Vanilla $/t | Change | Propellant share |
|---|---|---|---|---|---|---|---|
| Sparrow | $40M | — | $112k (280 t) | 4.0M | 2,050 | x1,955 | 0.3 % |
| Hawk | $150M | — | $250k (625 t) | 6.0M | 295 | x20,400 | 0.2 % |
| Falcon | $50M | $15M | $208k (520 t) | 0.76M | 667 | x1,136 | 1.4 % |
| Eagle | $90M | $18M | $18M (45,000 t) | 24k | 263 | x91 | 50 % |
| Pelican | $320M (auto) | $18.4M | $9M (3,000 t H2) | 23k | 250 | x91 | 33 % |
| Magpie | $660M (auto) | $29.5M | $14.4M | 11k | 120 | x91 | 33 % |
| Teratorn | $1.8B (auto) | $92M | $45M | 6.9k | 75 | x91 | 33 % |
| Condor | $2.0B (auto) | $10M | $12M (30,000 t) | 14.7k | 70 | x210 | 55 % |
| Al-Ice (small / heavy) | $10M / $25M (auto) | — | — | 250k | 125 | x2,000 | — |

The player's rockets burn that whole load on every launch, full or not (launch rule `LvFullTanks` in
Realistic Spacecraft; Eagle burns at least a tenth of it, one launch without the tanker flights).

"auto" means MoneyScale × vanilla build cost. Vanilla $/t counts the hardware of expendables and only the
fuel of reusables.

How these were set:

- **Sparrow and Hawk:** real expendable prices. Soyuz-2 is about $35–80M, Atlas V 551 about $150M.
- **Falcon:** Falcon 9 costs about $50M to build. A reflight costs about $15M: a new upper stage,
  refurbishment and recovery. Reused, it is about 5× cheaper per tonne than the Sparrow.
- **Eagle (Super Heavy):** about $90M to build, with an $18M fee per launch. Propellant is half the
  marginal cost, like Starship's targets.
- **Speculative nuclear launchers:** their fees keep their vanilla cost per tonne relative to Eagle, which
  preserves the vanilla progression.
- **Condor:** can't follow that rule. Its real propellant alone ($8k/t) costs more than the rule allows
  ($6.4k/t). Its $10M fee is about half Eagle's for the same 1,500 t payload: a next-generation design
  that is cheaper to turn around, but not by a token amount. At $14.7k/t it is about 40 % cheaper per
  tonne than Eagle, but now dearer than the Magpie ($11k/t). In vanilla it was the cheapest rocket of all.

## What is multiplied by 2000

| What | Vanilla | Now |
|---|---|---|
| Starting money (new games) | Solex $5M, ESA $4M, NASA $6M, World Government $100M | $10B, $8B, $12B, $200B |
| Contract money rewards | $15k – $1.5B | $30M – $3T |
| Facility upkeep (typical) | $10/day | $20,000/day (about $7M a year) |
| HQ upkeep | $100/day | $200,000/day |
| Research | $300/day | $600,000/day |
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

Billions of 2020 dollars a year, **space-relevant spending only**: science, exploration, human spaceflight,
launcher and technology R&D, communications satellites.

| Company | 2020 | 2026 | Real change | Basis |
|---|---|---|---|---|
| NASA | 18.5 | 16 | −14 % | published budgets |
| CNSA (China) | 5 | 8.5 | +70 % | rough estimate |
| Solex (SpaceX) | 4 | 7 | +75 % | non-Starlink revenue plus investment in Starship development |
| ESA | 4 | 3.6 | −10 % | published budgets |
| Roscosmos | 3.5 | 2.5 | −30 % | rough estimate |

- **Agencies:** the midpoint of the nominal and PPP budgets, with navigation, Earth observation, military,
  aeronautics and overhead removed.
- **Solex:** Starlink revenue is left out because communication satellites earn it in game.
- **Over time:** the amount changes linearly between two years of the schedule. It stays flat before the
  first year and after the last (nobody knows the 2040 budgets; add years in the config to change that).
- **Not multiplied by MoneyScale.** These are real dollars, like rocket and satellite prices.
  `[Funding] Scale` multiplies them all if they prove too generous: NASA's $18.5B a year is more than its
  $12B starting money, and about 80 times the cost of running research.
- **Player only.** AI companies have infinite money, and their income figure feeds their pricing decisions.
- **In the UI:** the funding is part of the monthly balance and has its own "Funding" row in the balance
  tooltip (English only). Nothing is stored in the save: the amount is computed from the game date.

## Build costs (facilities, ships, ship parts)

**Total cost = 2000 × the vanilla cost** (vanilla materials at vanilla prices). The materials, which now
follow realistic recipes from Realistic Rockets, are paid at real market prices. Everything else is a
money cost for labour, equipment and overheads.

| Build | Vanilla materials | Total now | Of which real-price materials |
|---|---|---|---|
| Launch pad | $24k | $48M | ~$5.2M (12 t of electronics is $3.6M) |
| Research lab | $74.5k | $149M | ~$5M |
| HQ | $200k | $400M | ~$22M |
| Iris | $6k | $12M | ~$46k |
| Stratos | $84k | $168M | ~$2.7M |
| Centaur | (assigned $12k) | $24M | ~$0.1M |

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
   - Eagle and the nuclear launchers: x91.
   - Condor: x210.

   Once you have Eagle, launches are about 15–20× cheaper relative to the rest of the economy than in
   vanilla. That is the "Starship effect". If the late game feels too easy, raise the fees.
2. **The Hawk goes up x20,400.** Its vanilla 200-tonne payload was the unrealistic part. It is now a real
   heavy expendable at about 1.5× the Sparrow's cost per tonne (Atlas V 551 vs Soyuz).
3. **Build costs include money even when you mined the materials yourself.** That money stands for labour
   and equipment. Set `BuildCostScale` to `0` to go back to vanilla totals.
4. **Humans are priced like a service.** Colonist income is scaled, so their price is too.
5. **The AI is unaffected.** Every AI company gets infinite money from the game.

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
| `ScaleHumanPrice` | true | Scale the price of humans. |
| `ScaleMoneyOfNextLoadedSave` | true | One-shot conversion of an old save, described above. |
| `LogLaunchFees` | true | Log each per-flight fee. |
| `[LaunchVehicles] <id>` | see table | `totalBuildCost, perFlightFee`. `auto` = MoneyScale × vanilla build cost. |
| `[CommSats] Enabled` | true | Real prices for communication satellites. false = 2000 × vanilla, as before. |
| `[CommSats] BuildCost` | 25000000 | Total build cost of one unit (module or satellite facility). |
| `[CommSats] Capacity` | 25000 | People one unit serves. |
| `[CommSats] IncomePerHumanPerMonth` | 100 | Monthly income per person served. |
| `[CommSats] MarketSize` | 100000000 | People served at the full price, per company and body. Income stops growing at 5× this. |
| `[CommSats] UpkeepPerDay` | 40000 | Upkeep of one unit in orbit. |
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
  (postfix on `OfferUIRow.SetData`).
- **Diagnostics:** the monthly balance breakdown is written to `LogOutput.log` (at most once a minute),
  and every value changed is listed in `BepInEx\RealisticEconomy_changes.txt`.

## Known limitations

- **The mission planner doesn't show the per-flight fee.** It is charged at launch and logged.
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

- `GameManager.EndGameToStartLoadFromFileAndModifySaveGameData` prefix: starting money.
- `CustomUpdate.LaunchVehicle.AfterLaunch` prefix: per-flight fee.
- Transpilers on `Contract.GiveRewards`, `ContractWindowInfo.SetData`,
  `PopUpWindowYesNo.ForContractSetRewards` (rewards) and `ResourcePrice.ToStringTranslation` (cost text).
- Prefix on `MyExtensions.ToPostfixString(float, ...)`: negative numbers.
- Funding: postfix on `ObjectInfoManager.CalculateMaintenanceCostsAndIncomePerDay` adds it to the income the
  daily settlement (`EconomySystem.OnEachDayChange`) pays, so it arrives before the costs are charged.
  Postfixes on `UIManager.UpdateUpkeepAndIncome` and `UpdateUpkeepAndIncomeTooltip` put it in the monthly
  balance and give it its own tooltip row.

**Build.** `src\build.ps1` uses the .NET Framework C# compiler (C# 5) that ships with Windows.
