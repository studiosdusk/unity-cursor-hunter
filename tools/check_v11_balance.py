"""Estimate elapsed time to all research, 19 clears and egg defeat using the authored board.
The simulator approximates aiming, spawn occupancy and draft order. Use --samples for
consecutive seeds, --matrix for purchase policies and --profiles for Main scene tests.
"""
import argparse
import json
import math
import random
import re
import struct
from functools import lru_cache
from pathlib import Path
from statistics import median

ROOT = Path(__file__).resolve().parents[1] / "Assets/CursorHunter"
DATA = ROOT / "Data/Resources"
BOARD = ROOT / "Progression/ResearchPrototype"
BASE = json.loads((DATA / "GameData/game-data.en.json").read_text())
GEMS = [item["id"] for item in BASE["gemstones"]]
BOSS_SECONDS = int(re.search(r"BossFieldDurationSeconds = (\d+)f",
                             (ROOT / "App/Runtime/HuntManager.cs").read_text())[1])
FIRST_CLEAR_MULTIPLIER = float(re.search(r"FirstClearHarvestMultiplier = ([\d.]+)m",
                                         (ROOT / "App/Runtime/HuntManager.Boss.cs").read_text())[1])
SAFETY = .74  # Reserve 26% of the timer for movement, missed casts and critical variance.
FIELD_AFTER_CLEAR = (16,)  # BossDefinition.RequiresFieldAfterClear


@lru_cache(maxsize=256)
def field(src, key):
    return re.search(r"^[ \t]*" + key + r": *(.*)$", src, re.M)[1].strip('"')


def cost(src):
    result = [0] * len(GEMS)
    for key, value in re.findall(r"currencyId: (\S+)\s+amount: (\d+)", src):
        result[GEMS.index(key)] += int(value)
    return result


def load_board():
    """Read serialized placement costs, including their extra gem rows."""
    src = (BOARD / "Maps/ResearchMap_v5.asset").read_text()
    definitions = {field(p.read_text(), "guid"): p.with_suffix("")
                   for p in BOARD.rglob("*.asset.meta")}
    nodes = {}
    for row in src.split("\n  - id: ")[1:]:
        node = row.splitlines()[0]
        file = definitions[re.search(r"guid: (\w+)", row)[1]]
        prices, extras = row.split("    extraCosts:")
        amounts = [cost(x) for x in prices.split("    - ")[1:]]
        for i, x in enumerate(extras.split("    - items:")[1:]):
            amounts[i] = [a + b for a, b in zip(amounts[i], cost(x))]
        before = re.findall(r"    - (node\.\w+)", extras)
        need = int(field(row, "requiredPrerequisites"))
        effect = [float(x) for x in re.findall(r"levelDelta: (\S+)", file.read_text())]
        assert len(amounts) == len(effect), node
        nodes[node] = (file.stem.replace("template.", ""), amounts, before, need, effect)
    return nodes


def catalog(folder, order):
    assets = [p.read_text() for p in (DATA / folder).glob("*.asset")]
    return sorted(assets, key=lambda src: int(field(src, order)))


NODES = load_board()
PRICES = [row for node in NODES.values() for row in node[1]]
EGG = [(max(row) * 13 + 9) // 10 for row in zip(*PRICES)]
SPECIES = catalog("Pets", "order")
PETS = [struct.unpack("<6q", bytes.fromhex(field(p, "price")).ljust(48, b"\0"))
        for p in SPECIES if field(p, "price")]
BOSS_DATA = catalog("BossDefinitions", "stage")
BOSSES = [cost(p) for p in BOSS_DATA]
HP = [int(field(b, "maxHealth")) for b in BOSS_DATA]
WORLDS = catalog("WorldStages", "displayOrder")
TORNADO = (ROOT / "Combat/Prefabs/Skills/TornadoSkillController.prefab").read_text()
# Extrapolate contact frequency from the original 8 second cast cycle and path width.
TORNADO_RATE = .08 * 8 / float(field(TORNADO, "CooldownSeconds")) * float(field(TORNADO, "RadiusMultiplier"))
TORNADO_DAMAGE = float(field(TORNADO, "DamageMultiplier"))


def boss_dps(ranks, pet, world, traits, relics, feather_levels):
    """One target. Effective hits/s are conservative estimates from Main-scene runs."""
    bonus = {}
    for node, rank in ranks.items():
        if rank:
            name, _, _, _, values = NODES[node]
            stat = name if name.endswith(".unlock") else name.rsplit(".", 1)[0]
            bonus[stat] = bonus.get(stat, 0) + sum(values[:rank])
    crit_damage = 1.5 + bonus.get("cursor.critical_damage", 0)
    if "valor_ring" in relics:
        crit_damage += RELIC_VALUE["valor_ring"]
    if "boss_slayer" in traits:
        crit_damage += BOSS_CRIT_BONUS
    if "triple_critical" in traits:
        crit_damage *= 1 + CRIT_BURST_CHANCE * (CRIT_BURST_DAMAGE - 1)
    chance = 5 + bonus.get("cursor.critical", 0)
    if "rainbow_feather" in relics:
        chance += min(FEATHER_CAP, RELIC_VALUE["rainbow_feather"] * feather_levels)
    crit = 1 + min(1., chance / 100) * (crit_damage - 1)
    attack = (2 + bonus.get("cursor.attack", 0)) / (.8 + bonus.get("cursor.interval", 0))
    follower = 0
    if pet:
        species = SPECIES[pet - 1]
        follower = (float(field(species, "damage")) / float(field(species, "attackInterval"))
                    * float(field(WORLDS[world], "petDamageMultiplier")))
    # Single-target approximations. Extra headshots / bolts target distinct enemies.
    spells = 0
    for key, base, rate, scales in (("magic_ball", 5, .08, True), ("tornado", TORNADO_DAMAGE, TORNADO_RATE, True),
                                    ("headshot", 15, .42, False), ("thunder", 30, .24, False),
                                    ("flame_exhaust", 55, .21, False), ("laser", 70, .27, False)):
        if "skill." + key + ".unlock" in bonus:
            hits = 1 + bonus.get("skill." + key + ".count", 0) if scales else 1
            spells += (base + bonus.get("skill." + key + ".damage", 0)) * rate * hits
    spells *= float(field(WORLDS[world], "skillDamageMultiplier"))
    boss = 1 + bonus.get("cursor.boss_damage", 0)
    if "scales_of_judgment" in relics:
        boss += RELIC_VALUE["scales_of_judgment"]
    if "red_potion" in relics:
        attack *= 1 + RELIC_VALUE["red_potion"] / 100
    skill = follower * .84 + spells
    if "blue_potion" in relics:
        skill *= 1 + RELIC_VALUE["blue_potion"] / 100
    return (attack * .94 + skill) * crit * boss


# (Original HP, revised HP) from the v11 balance pass. World effects do not enter this ratio.
OLD_HP = [10, 23, 30, 45, 68, 90, 128, 150, 180, 270]
V7_HP = [10, 26, 34, 52, 78, 99, 150, 165, 198, 297]
RATE = [(1 + 2 * (hp - old) / old) * (1.3 if i >= 3 else 4 / 3 if i in (1, 2) else 1)
        * (1.3 if i in (5, 6) else 1)  # Snow Fairy and Hive, same as MonsterEconomy.GemMultiplier
        for i, (hp, old) in enumerate(zip(V7_HP, OLD_HP))]
XP = [int(field((DATA / f"MonsterDefinitions/Monster{i:02}.asset").read_text(), "experienceReward"))
      for i in range(1, 11)]
CARDS = sorted(p.stem.split(".")[1] for p in (DATA / "TraitCardDefinitions").glob("*.asset"))
PIGGY = (DATA / "TraitCardDefinitions/trait_card.piggy_bank.asset").read_text().split("    piggyBank:", 1)[1]
PIGGY_THRESHOLD = int(field(PIGGY, "killThreshold"))
PIGGY_BONUS = int(field(PIGGY, "bonusPercent"))
BURST = (DATA / "TraitCardDefinitions/trait_card.triple_critical.asset").read_text().split("    criticalBurst:", 1)[1]
CRIT_BURST_CHANCE = float(field(BURST, "chancePercent")) / 100
CRIT_BURST_DAMAGE = float(field(BURST, "damageMultiplier"))
SLAYER = (DATA / "TraitCardDefinitions/trait_card.boss_slayer.asset").read_text().split("    bossCriticalBonus:", 1)[1]
BOSS_CRIT_BONUS = float(field(SLAYER, "criticalMultiplierBonus"))
RELIC_VALUE = {r["id"].split(".")[-1]: r["effectValue"] for r in BASE["relics"]}
FEATHER_CAP = next(r["effectValue2"] for r in BASE["relics"] if r["id"] == "relic.rainbow_feather")
RELIC_CHANCE, = {r["dropChancePercent"] / 100 for r in BASE["relics"]}
TELESCOPE_BONUS = next(r["effectValue"] for r in BASE["relics"] if r["id"] == "relic.telescope") / 100
RELICS = sorted(p.stem.split(".")[1] for p in (DATA / "RelicDefinitions").glob("*.asset"))
DROP = [.60, .54, .354, .204, .084, .039]
WORLD = [{k: float(field(w, k + "Multiplier")) for k in
          ("monsterExperience", "monsterProduction", "gemstone", "petDamage", "skillDamage")} for w in WORLDS]


def level_cost(level):
    late = max(0, level - 24)
    return 250 + 70 * (level - 1) + 2 * late ** 2 + late ** 3 // 4


def model(pet_first, efficiency, downtime, profiles_path=None, report=None, bank="early", seed=11,
          failures=0, no_buffs=False, boss_window=SAFETY, boss_power=1., raid_checks=None, events=None,
          research_checks=None):
    rng = random.Random(seed)
    pool = RELICS.copy()
    rng.shuffle(pool)
    draft = [x for x in CARDS if x != "piggy_bank"]
    rng.shuffle(draft)
    if bank == "early":
        draft.insert(0, "piggy_bank")
    elif bank == "late":
        draft.append("piggy_bank")
    relics, traits = set(), set()
    feather_level = 0
    field_runs = last_raid_run = xp = payments = 0
    intro_carrier_seen = False
    level = 1
    wait = longest = 0
    wallet = [item["amount"] for item in BASE["gemstones"]]
    pet = clear = elapsed = world = points = 0
    opened = [0]
    ranks = dict.fromkeys(NODES, 0)
    remaining = NODES.copy()
    owned = {"monster.01"}
    duration = 15
    monsters = {m["id"]: [m["productionCount"], m["spawnIntervalSeconds"],
                          GEMS.index(m["gemstoneId"]), m["garnetReward"] + m["gemstoneAmount"]]
                for m in BASE["monsters"]}
    profiles = []
    bank_income = [0] * 6
    rate = [efficiency] * 6 if isinstance(efficiency, (float, int)) else efficiency

    def milestone(kind, name):
        if events is not None:
            events.append((elapsed / 60, world, field_runs, kind, name))

    def earn_xp(value):
        nonlocal xp, level, points
        if "lucky_settlement" in traits and rng.randrange(6) == 5:
            value *= 6
        xp += int(value)
        while level < 106 and xp >= level_cost(level):
            xp -= level_cost(level)
            level += 1
            points += 1 + int("adventurers_bag" in relics and level % 5 == 0)
        while not no_buffs and len(traits) < len(draft) and points >= len(traits) + 1:
            card = draft[len(traits)]
            if card == "piggy_bank" and bank == "late" and clear < 19:
                break
            points -= len(traits) + 1
            traits.add(card)

    def field_seconds():
        return min(30, duration + 5 * ("warrior_armor" in relics))

    def normal_gems():
        return (1 + .2 * ("treasure_chest" in relics)) * (1 + .1 * ("compass" in relics))

    def production(seconds):
        for i, (key, (size, period, k, value)) in enumerate(monsters.items()):
            if key in owned:
                waves = math.ceil(seconds / (period * (.9 if "megaphone" in relics else 1)) - 1e-6)
                yield i, k, waves * size * WORLD[world]["monsterProduction"], value * RATE[i]

    def record_victory(stage, pet_count, dps, when):
        nonlocal last_raid_run
        rewards = BOSSES[stage]
        if stage < len(BOSSES) - 1:
            # Entry snapshot: all ordinary waves, without random procs or one-off trait bonuses.
            scale = WORLD[world]["gemstone"]
            ceiling = [0.] * len(GEMS)
            for _, k, count, value in production(field_seconds()):
                ceiling[k] += math.ceil(count - 1e-6) * value * normal_gems()
            rewards = [int(max(base, math.ceil(FIRST_CLEAR_MULTIPLIER * amount - 1e-6)) * scale + 1e-6) if amount else 0
                       for base, amount in zip(rewards, ceiling)]
            if raid_checks is not None:
                raid_checks.append((stage + 1, sum(ranks.values()), world, rewards,
                                    [int(amount * scale + 1e-6) for amount in ceiling], field_runs - last_raid_run))
            last_raid_run = field_runs
        if profiles_path:
            profiles.append(f"{pet_count} {world} " + " ".join(f"{k}={v}" for k, v in ranks.items()))
        if report is not None:
            report.append((stage + 1, round(when / 60, 1), field(WORLDS[world], "stableId"),
                           pet_count, HP[stage], round(HP[stage] / BOSS_SECONDS, 1),
                           round(dps, 1), round(HP[stage] / dps, 1), level, sum(ranks.values()), *rewards))
        return rewards

    def affordable(price):
        return all(a >= b for a, b in zip(wallet, price))

    def pay(price):
        nonlocal wait
        assert affordable(price)
        wait = 0
        for i, value in enumerate(price):
            wallet[i] -= value

    def discounted(row):
        if "ancient_book" not in relics:
            return row
        return [(x * 93 + 50) // 100 for x in row]

    def buy_pets():
        nonlocal pet
        while pet < len(PETS) and affordable(PETS[pet]):
            pay(PETS[pet])
            pet += 1
            milestone("pet", pet)

    def eligible_prices():
        for node, (name, rows, deps, required, _) in remaining.items():
            rank = ranks[node]
            if required and sum(ranks[d] > 0 for d in deps) < required:
                continue
            target = ".".join(name.split(".")[:2])
            if name.startswith(("skill.", "monster.")) and not name.endswith(".unlock") and target not in owned:
                continue
            yield node, discounted(rows[rank])

    def available():
        for node, row in eligible_prices():
            if affordable(row):
                yield max((k for k, x in enumerate(row) if x), default=0), sum(row), node

    while elapsed < 720 * 60:
        if pet_first:
            buy_pets()
        while True:
            # Same policy as bulk research: lower gem tier first, then total cost.
            item = min(available(), default=None)
            if item is None:
                break
            node = item[-1]
            name, rows, _, _, effects = NODES[node]
            pay(discounted(rows[ranks[node]]))
            delta = effects[ranks[node]]
            ranks[node] += 1
            milestone("research", name)
            if ranks[node] == len(rows):
                del remaining[node]
            key = ".".join(name.split(".")[:2])
            if name.endswith(".unlock"):
                owned.add(key)
            elif ".duration." in name:
                duration += delta
            elif ".spawn." in name:
                monsters[key][1] = round(monsters[key][1] - delta, 5)
            elif ".value." in name:
                monsters[key][3] += delta
        if not pet_first:
            buy_pets()
        data = WORLD[world]
        # Use the expected critical multiplier and only feather levels gained since acquisition.
        dps = boss_dps(ranks, pet, world, traits, relics, level - feather_level + 1) * boss_power
        needs_field = clear in FIELD_AFTER_CLEAR and field_runs == last_raid_run
        # After the last upgrade, a late Rainbow Feather can leave even a fully equipped
        # player outside the conservative threshold. Try the actual timer before waiting.
        window = 1. if not remaining and pet == len(PETS) else boss_window
        if not needs_field and clear < len(BOSSES) - 1 and HP[clear] <= dps * BOSS_SECONDS * window:
            elapsed += HP[clear] / dps + downtime + failures * (BOSS_SECONDS + downtime)
            for k, value in enumerate(record_victory(clear, pet, dps, elapsed)):
                wallet[k] += value
            clear += 1
            milestone("boss", clear)
            earn_xp((40 + 10 * clear) * (1 + .2 * ("monster_meat" in relics)))
            if world + 1 < len(WORLDS):
                target = WORLDS[world + 1]
                if clear >= max(int(field(target, "requiredBossStage")),
                                sum(int(field(w, "pointCost")) for w in WORLDS[:world+2])):
                    world += 1
                    opened.append(elapsed)
            continue
        # The timing target includes boss 19. A cheaper board can be finished
        # before its clear, while XP and relics can still raise boss damage.
        if clear == 19 and pet == len(PETS) and not remaining and affordable(discounted(EGG)):
            pay(discounted(EGG))
            milestone("egg", "egg")
            elapsed += 25 + downtime
            dragon_dps = boss_dps(ranks, pet + 1, world, traits, relics, level - feather_level + 1)
            record_victory(clear, pet + 1, dragon_dps, elapsed + downtime + HP[-1] / dragon_dps)
            if profiles_path:
                profiles_path.write_text("\n".join(profiles) + "\n")
            return [t / 60 for t in opened], elapsed / 60, (level, len(traits), len(relics), field_runs,
                                                           payments, bank_income[0], longest)
        seconds = field_seconds()
        gem = data["gemstone"] * normal_gems() * (1 + .02 * ("four_leaf_clover" in relics))
        fever = 1 + 5 / seconds if "fever_time" in traits else 1
        harvest = [0.0] * len(GEMS)
        kills = experience = spawned = 0
        for i, k, count, value in production(seconds):
            slain = count * rate[world]
            spawned += count
            kills += slain
            experience += slain * XP[i]
            harvest[k] += slain * gem * value
        # For a uniform kill stream, approximate peak occupancy by survivors plus one wave.
        cap = int(field(WORLDS[world], "sharedMonsterAliveLimit")) if "sharedMonsterAliveLimit" in WORLDS[world] else 160
        ratio = min(1, (cap or 160) / max(1, spawned - kills + spawned / seconds))
        kills = int(kills * ratio)
        income = [int(value * ratio * fever) for value in harvest]
        chest = int(100 * data["gemstone"]) if "treasure_chest" in traits else 0
        income[0] += chest
        bonuses = [0] * len(GEMS)
        if "piggy_bank" in traits and kills >= PIGGY_THRESHOLD:
            # Uniform kill stream. Only include fever time already elapsed at the threshold.
            fraction = PIGGY_THRESHOLD / kills
            prefix = fraction + max(0., fraction - (2 - fever))
            saved = [int(value * ratio * prefix) for value in harvest]
            saved[0] += chest  # Assume the opening chest was broken before the threshold.
            bonuses = [value * PIGGY_BONUS // 100 for value in saved]
        if any(bonuses):
            payments += 1
        if research_checks is not None and remaining:
            # With this field's yield, which gem delays the nearest eligible research?
            # Exclude purchases that need an as-yet undiscovered gem.
            gains = [a + b for a, b in zip(income, bonuses)]
            options = []
            for node, row in eligible_prices():
                waits = [0 if cost <= have else (cost - have) / gain if gain else math.inf
                         for cost, have, gain in zip(row, wallet, gains)]
                longest_wait = max(waits)
                if math.isfinite(longest_wait):
                    options.append((longest_wait, sum(row), node, waits.index(longest_wait)))
            if options:
                tier = max(k for k, gain in enumerate(gains) if gain)
                research_checks.append((tier, min(options)[-1], wallet[1]))
        for k, value in enumerate(income):
            bank_income[k] += bonuses[k]
            wallet[k] += value + bonuses[k]
        field_runs += 1
        chance = len(pool) * (RELIC_CHANCE + (TELESCOPE_BONUS if "telescope" in relics else 0)) * DROP[world]
        found = False
        if pool and not no_buffs:
            if field_runs == 3 and not intro_carrier_seen:
                found = kills > 0  # The guaranteed carrier is the first spawn.
            else:
                roll = rng.random()
                found = roll < 1 - (1 - chance) ** kills
                if field_runs <= 2:
                    # Include surviving monsters in the appearance check, without awarding their relics.
                    intro_carrier_seen |= roll < 1 - (1 - chance) ** max(kills, int(spawned * ratio))
        earn_xp(experience * data["monsterExperience"] * fever * ratio *
                (1 + .2 * ("monster_meat" in relics)) * (1 + .1 * ("hunting_wisdom" in traits)))
        if found:
            relic = pool.pop()
            if relic == "rainbow_feather":
                feather_level = level
            relics.add(relic)
        elapsed += seconds + downtime
        wait += 1
        longest = max(longest, wait)
    raise ValueError(f"No egg after 12h, wallet={wallet}, ranks={sum(ranks.values())}, pet={pet}")


def full_research_harvest(seconds=30, megaphone=True):
    """Upper bound per currency before variable bonuses and the shared population cap."""
    payout = [0.] * len(GEMS)
    for i, monster in enumerate(BASE["monsters"]):
        def bonus(kind):
            prefix = monster["id"] + "." + kind + "."
            return sum(sum(values) for name, *_, values in NODES.values() if name.startswith(prefix))
        interval = (monster["spawnIntervalSeconds"] - bonus("spawn")) * (.9 if megaphone else 1.)
        waves = math.ceil(seconds / interval - 1e-6)
        kills = monster["productionCount"] * waves * WORLD[-1]["monsterProduction"]
        value = monster["garnetReward"] + monster["gemstoneAmount"] + bonus("value")
        payout[GEMS.index(monster["gemstoneId"])] += kills * value * RATE[i] * WORLD[-1]["gemstone"]
    return payout


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--efficiency", type=float, default=.8)
    parser.add_argument("--downtime", type=float, default=6)
    parser.add_argument("--failures", type=float, default=0, help="Expected timeouts per boss")
    parser.add_argument("--boss-window", type=float, default=SAFETY,
                        help="Fraction of the 30s timer the simulated player will risk before entering a raid")
    parser.add_argument("--boss-power", type=float, default=1.,
                        help="Sensitivity multiplier for estimated boss DPS, independent of field kill rate")
    parser.add_argument("--seed", type=int, default=11)
    parser.add_argument("--samples", type=int, default=1,
                        help="Consecutive seeds starting at --seed. Details and profiles use the first seed.")
    parser.add_argument("--matrix", action="store_true")
    parser.add_argument("--profiles", type=Path)
    parser.add_argument("--detail", action="store_true")
    parser.add_argument("--check-raids", action="store_true",
                        help="Check the first-clear reward floor and count raids without an intervening hunt")
    args = parser.parse_args()
    assert (len(NODES), len(PRICES), len(PETS), len(BOSSES), len(WORLDS), len(CARDS)) == (146, 176, 6, 20, 6, 14)
    if not (0 < args.efficiency <= 1 and args.downtime >= 0 and args.failures >= 0):
        parser.error("Require 0 < efficiency <= 1 and nonnegative downtime/failures")
    if not (0 < args.boss_window <= 1 and 0 < args.boss_power < math.inf):
        parser.error("Require 0 < boss-window <= 1 and positive finite boss-power")
    if args.samples < 1:
        parser.error("Require at least one sample")
    print("Research totals", list(map(sum, zip(*PRICES))), "Egg", EGG)
    if args.matrix:
        for faster in (False, True):
            payout = full_research_harvest(megaphone=faster)
            print("Space, 30s full harvest, megaphone", faster, [round(v) for v in payout],
                  "ratios", [round(a/b, 2) for a, b in zip(payout, payout[1:])])
    for bank in (("early", "late", "never") if args.matrix else ("early",)):
        for first in (False, True):
            report = []
            checks = [] if args.check_raids else None
            worlds, egg, stats = model(first, args.efficiency, args.downtime,
                                       args.profiles if not first and bank == "early" else None,
                                       report, bank, args.seed, args.failures, boss_window=args.boss_window,
                                       boss_power=args.boss_power, raid_checks=checks)
            policy = "Pets first" if first else "Research first"
            print(policy, bank, "worlds", [round(w, 1) for w in worlds],
                  f"egg {egg:.1f} min, space to break {egg-worlds[-1]:.1f} min",
                  "level/traits/relics/runs/paid/bankG/longestWait", stats)
            if args.samples > 1:
                times = [(worlds[-1], egg)]
                for seed in range(args.seed + 1, args.seed + args.samples):
                    opened, end, _ = model(first, args.efficiency, args.downtime, bank=bank, seed=seed,
                                           failures=args.failures, boss_window=args.boss_window,
                                           boss_power=args.boss_power, raid_checks=checks)
                    times.append((opened[-1], end))
                # Compute the interval for each playthrough before taking the median.
                intervals = [end - start for start, end in times]
                print(policy, bank, f"n={len(times)} medians (minutes):",
                      f"space {median(start for start, _ in times):.1f},",
                      f"egg {median(end for _, end in times):.1f},",
                      f"space to break {median(intervals):.1f},",
                      f"20-30 min: {sum(20 <= x <= 30 for x in intervals)}/{len(times)}")
            if args.detail:
                print("boss minute world pet hp required_dps estimated_dps fight_seconds level ranks", *GEMS)
                for row in report:
                    print(*row)
            if checks:
                print("stage min_ranks max_ranks median_hunts consecutive_raids largest_single_hunt", *GEMS)
                for stage in range(1, len(BOSSES)):
                    rows = [r for r in checks if r[0] == stage]
                    print(stage, min(r[1] for r in rows), max(r[1] for r in rows),
                          median(r[5] for r in rows), sum(r[5] == 0 for r in rows),
                          *map(max, zip(*(r[4] for r in rows))))
                for stage, ranks, world, rewards, ceiling, _ in checks:
                    for gem, amount, harvest in zip(GEMS, rewards, ceiling):
                        # Settlement truncates the world-scaled reward to whole gemstones.
                        if amount < math.floor(FIRST_CLEAR_MULTIPLIER * harvest):
                            raise SystemExit(f"Stage {stage}, {ranks} ranks, world {world + 1}: "
                                             f"{gem} pays {amount}, below {FIRST_CLEAR_MULTIPLIER} x {harvest}")
