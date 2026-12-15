"""Estimate elapsed time to all research, 19 clears and egg defeat using the authored board.
The simulator approximates aiming, spawn occupancy and draft order. Use --matrix for
sensitivity and --profiles to exercise the same builds in isolated Main scene tests.
"""
import argparse
import json
import math
import random
import re
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "Assets/CursorHunter"
DATA = ROOT / "Data/Resources"
BOARD = ROOT / "Progression/ResearchPrototype"
BASE = json.loads((DATA / "GameData/game-data.en.json").read_text())
GEMS = [item["id"] for item in BASE["gemstones"]]
BOSS_SECONDS = int(re.search(r"BossFieldDurationSeconds = (\d+)f",
                             (ROOT / "App/Runtime/HuntManager.cs").read_text())[1])
SAFETY = .74  # Reserve 26% of the timer for movement, missed casts and critical variance.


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


def boss_dps(ranks, pet, world):
    """One target. Effective hits/s are conservative estimates from Main-scene runs."""
    bonus = {}
    for node, rank in ranks.items():
        if rank:
            name, _, _, _, values = NODES[node]
            stat = name if name.endswith(".unlock") else name.rsplit(".", 1)[0]
            bonus[stat] = bonus.get(stat, 0) + sum(values[:rank])
    crit = 1 + (5 + bonus.get("cursor.critical", 0)) / 100 * (.5 + bonus.get("cursor.critical_damage", 0))
    attack = (2 + bonus.get("cursor.attack", 0)) / (.8 + bonus.get("cursor.interval", 0))
    follower = 0
    if pet:
        species = SPECIES[pet - 1]
        follower = (float(field(species, "damage")) / float(field(species, "attackInterval"))
                    * float(field(WORLDS[world], "petDamageMultiplier")))
    # Single-target approximations. Extra headshots / bolts target distinct enemies.
    spells = 0
    for key, base, rate, scales in (("magic_ball", 5, .08, True), ("tornado", 10, .08, True),
                                    ("headshot", 15, .42, False), ("thunder", 30, .24, False),
                                    ("flame_exhaust", 55, .21, False), ("laser", 70, .27, False)):
        if "skill." + key + ".unlock" in bonus:
            hits = 1 + bonus.get("skill." + key + ".count", 0) if scales else 1
            spells += (base + bonus.get("skill." + key + ".damage", 0)) * rate * hits
    spells *= float(field(WORLDS[world], "skillDamageMultiplier"))
    return (attack * .94 + follower * .84 + spells) * crit * (1 + bonus.get("cursor.boss_damage", 0))


# (Original HP, revised HP) from the v11 balance pass. World effects do not enter this ratio.
OLD_HP = [10, 23, 30, 45, 68, 90, 128, 150, 180, 270]
V7_HP = [10, 26, 34, 52, 78, 99, 150, 165, 198, 297]
RATE = [(1 + 2 * (hp - old) / old) * (1.3 if i >= 3 else 1)
        for i, (hp, old) in enumerate(zip(V7_HP, OLD_HP))]
XP = [int(field((DATA / f"MonsterDefinitions/Monster{i:02}.asset").read_text(), "experienceReward"))
      for i in range(1, 11)]
CARDS = sorted(p.stem.split(".")[1] for p in (DATA / "TraitCardDefinitions").glob("*.asset"))
RELICS = sorted(p.stem.split(".")[1] for p in (DATA / "RelicDefinitions").glob("*.asset"))
DROP = [1, .9, .59, .34, .14, .065]
WORLD = [{k: float(field(w, k + "Multiplier")) for k in
          ("monsterExperience", "monsterProduction", "gemstone", "petDamage", "skillDamage")} for w in WORLDS]


def level_cost(level):
    late = max(0, level - 24)
    return 250 + 70 * (level - 1) + 2 * late ** 2 + late ** 3 // 4


def model(pet_first, efficiency, downtime, profiles_path=None, report=None, bank="early", seed=11,
          failures=0, no_buffs=False, boss_window=SAFETY, boss_power=1.):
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
    field_runs = xp = payments = 0
    level = 1
    wait = longest = 0
    wallet = [item["amount"] for item in BASE["gemstones"]]
    pet = clear = elapsed = world = points = 0
    opened = [0]
    ranks = dict.fromkeys(NODES, 0)
    owned = {"monster.01"}
    duration = 15
    monsters = {m["id"]: [m["productionCount"], m["spawnIntervalSeconds"],
                          GEMS.index(m["gemstoneId"]), m["garnetReward"] + m["gemstoneAmount"]]
                for m in BASE["monsters"]}
    profiles = []
    bank_income = [0] * 6
    rate = [efficiency] * 6 if isinstance(efficiency, (float, int)) else efficiency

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

    def boss_rewards(stage, apply_world):
        if stage == len(BOSSES) - 1 and apply_world:
            return BOSSES[stage]
        unlocked = {monsters[x][2] for x in owned if x in monsters}
        multiplier = WORLD[world]["gemstone"] if apply_world else 1
        return [int(amount * multiplier) if i in unlocked else 0 for i, amount in enumerate(BOSSES[stage])]

    def record_victory(stage, pet_count, dps, when):
        rewards = boss_rewards(stage, True)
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

    def available():
        for node, (name, rows, deps, required, _) in NODES.items():
            rank = ranks[node]
            if rank >= len(rows) or sum(ranks[d] > 0 for d in deps) < required:
                continue
            target = ".".join(name.split(".")[:2])
            if name.startswith(("skill.", "monster.")) and not name.endswith(".unlock") and target not in owned:
                continue
            row = discounted(rows[rank])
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
        dps = boss_dps(ranks, pet, world) * boss_power
        # Permanent stats only. Treat critical burst as an expectation, not a forced roll.
        dps *= (1 + .16 * ("red_potion" in relics) + .13 * ("blue_potion" in relics))
        dps *= (1 + .17 * ("valor_ring" in relics) + .17 * ("boss_slayer" in traits))
        dps *= 1 + .45 * ("triple_critical" in traits)
        if clear < len(BOSSES) - 1 and HP[clear] <= dps * BOSS_SECONDS * boss_window:
            elapsed += HP[clear] / dps + downtime + failures * (BOSS_SECONDS + downtime)
            for k, value in enumerate(record_victory(clear, pet, dps, elapsed)):
                wallet[k] += value
            clear += 1
            earn_xp((40 + 10 * clear) * (1 + .2 * ("monster_meat" in relics)))
            if world + 1 < len(WORLDS):
                target = WORLDS[world + 1]
                if clear >= max(int(field(target, "requiredBossStage")),
                                sum(int(field(w, "pointCost")) for w in WORLDS[:world+2])):
                    world += 1
                    opened.append(elapsed)
            continue
        if pet == len(PETS) and sum(ranks.values()) == len(PRICES) and affordable(discounted(EGG)):
            pay(discounted(EGG))
            if clear != 19:
                raise ValueError(f"Only {clear} bosses reachable at mastery")
            elapsed += 25 + downtime
            dragon_dps = boss_dps(ranks, pet + 1, world)
            record_victory(clear, pet + 1, dragon_dps, elapsed + downtime + HP[-1] / dragon_dps)
            if profiles_path:
                profiles_path.write_text("\n".join(profiles) + "\n")
            return [t / 60 for t in opened], elapsed / 60, (level, len(traits), len(relics), field_runs,
                                                           payments, bank_income[0], longest)
        seconds = min(30, duration + 5 * ("warrior_armor" in relics))
        gem = data["gemstone"] * (1 + .2 * ("treasure_chest" in relics))
        gem *= (1 + .02 * ("four_leaf_clover" in relics)) * (1 + .10 * ("compass" in relics))
        fever = 1 + 5 / seconds if "fever_time" in traits else 1
        harvest = [0.0] * len(GEMS)
        kills = experience = spawned = 0
        for i, (key, (size, period, k, value)) in enumerate(monsters.items()):
            if key in owned:
                waves = math.ceil(seconds / (period * (.9 if "megaphone" in relics else 1)) - 1e-6)
                count = waves * size * data["monsterProduction"]
                slain = count * rate[world]
                spawned += count
                kills += slain
                experience += slain * XP[i]
                harvest[k] += slain * gem * value * RATE[i] * fever
        # For a uniform kill stream, approximate peak occupancy by survivors plus one wave.
        cap = int(field(WORLDS[world], "sharedMonsterAliveLimit")) if "sharedMonsterAliveLimit" in WORLDS[world] else 160
        ratio = min(1, (cap or 160) / max(1, spawned - kills + spawned / seconds))
        kills = int(kills * ratio)
        payments_now = 0
        if "piggy_bank" in traits:
            payments_now = min(10 - payments, kills // 100)
            payments += payments_now
        income = boss_rewards(max(0, clear - 1), False)
        for k, value in enumerate(harvest):
            bank_income[k] += income[k] * payments_now
            wallet[k] += int(value * ratio) + income[k] * payments_now
        if "treasure_chest" in traits:
            wallet[0] += int(100 * data["gemstone"])
        field_runs += 1
        chance = len(pool) * (.0006 if "telescope" in relics else .0001) * DROP[world]
        if pool and not no_buffs and (field_runs == 3 or rng.random() < 1 - (1 - chance) ** kills):
            relics.add(pool.pop())
        earn_xp(experience * data["monsterExperience"] * fever * ratio *
                (1 + .2 * ("monster_meat" in relics)) * (1 + .1 * ("hunting_wisdom" in traits)))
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
    parser.add_argument("--matrix", action="store_true")
    parser.add_argument("--profiles", type=Path)
    parser.add_argument("--detail", action="store_true")
    args = parser.parse_args()
    assert (len(NODES), len(PRICES), len(PETS), len(BOSSES), len(WORLDS), len(CARDS)) == (146, 176, 6, 20, 6, 14)
    if not (0 < args.efficiency <= 1 and args.downtime >= 0 and args.failures >= 0):
        parser.error("Require 0 < efficiency <= 1 and nonnegative downtime/failures")
    if not (0 < args.boss_window <= 1 and 0 < args.boss_power < math.inf):
        parser.error("Require 0 < boss-window <= 1 and positive finite boss-power")
    print("Research totals", list(map(sum, zip(*PRICES))), "Egg", EGG)
    if args.matrix:
        for faster in (False, True):
            payout = full_research_harvest(megaphone=faster)
            print("Space, 30s full harvest, megaphone", faster, [round(v) for v in payout],
                  "ratios", [round(a/b, 2) for a, b in zip(payout, payout[1:])])
    for bank in (("early", "late", "never") if args.matrix else ("early",)):
        for first in (False, True):
            report = []
            worlds, egg, stats = model(first, args.efficiency, args.downtime,
                                       args.profiles if not first and bank == "early" else None,
                                       report, bank, args.seed, args.failures, boss_window=args.boss_window,
                                       boss_power=args.boss_power)
            print("Pets first" if first else "Research first", bank, "worlds", [round(w, 1) for w in worlds],
                  f"egg {egg:.1f} min, space to payment {egg-worlds[-1]-(25+args.downtime)/60:.1f} min", "level/traits/relics/runs/paid/bankG/longestWait", stats)
            if args.detail:
                print("boss minute world pet hp required_dps estimated_dps fight_seconds level ranks", *GEMS)
                for row in report:
                    print(*row)
