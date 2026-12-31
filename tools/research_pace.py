"""Compare purchase gaps across research-first and pet-first runs on the authored Main map."""
import argparse
import math
from statistics import median

from check_v11_balance import FIELD_AFTER_CLEAR, FIRST_CLEAR_MULTIPLIER, GEMS, NODES, WORLDS, field, model


def more_expensive(previous, current):
    # The book rounds each gem separately. Small increases must remain visible after rounding.
    def with_book(row):
        return sum((x * 93 + 50) // 100 for x in row)

    return (all(a <= b for a, b in zip(previous, current))
            and sum(previous) < sum(current) and with_book(previous) < with_book(current))


def price_checks():
    # Compare even the last rank of every parent with the first rank of each child.
    for name, rows, parents, _, _ in NODES.values():
        for parent in parents:
            previous, prices, *_ = NODES[parent]
            if not more_expensive(prices[-1], rows[0]):
                yield previous, name
        for rank, (a, b) in enumerate(zip(rows, rows[1:]), 1):
            if not more_expensive(a, b):
                yield name, rank + 1


def route(pets_first, seed, efficiency, downtime, window, bank, shortages=None):
    events, raids = [], []
    worlds, end, stats = model(pets_first, efficiency, downtime, seed=seed, boss_window=window,
                               bank=bank, events=events, raid_checks=raids, research_checks=shortages)
    metrics = {'finish': end, 'space-to-egg': end - worlds[-1], 'level': stats[0],
               'traits': stats[1], 'hunts': stats[3]}
    for stage, _, _, rewards, ceiling, hunts in raids:
        if stage - 1 in FIELD_AFTER_CLEAR and hunts < 1:
            raise ValueError(f'Missing required field before stage {stage}, seed {seed}')
        metrics[f'consecutive/{stage}'] = int(hunts == 0)
        if 15 <= stage <= 18:
            metrics[f'hunts-before/{stage}'] = hunts
        if any(amount < math.floor(FIRST_CLEAR_MULTIPLIER * cap) for amount, cap in zip(rewards, ceiling)):
            raise ValueError(f'First clear underpays at stage {stage}, seed {seed}')
    transitions = list(zip([(0, 0, 0)] + events, events))
    for i, start in enumerate(worlds):
        world = field(WORLDS[i], 'stableId')
        section = [e for e in events if e[1] == i]
        metrics[world + '/minutes'] = (worlds + [end])[i + 1] - start
        metrics[world + '/ranks'] = sum(e[3] == 'research' for e in section)
        # Number of field battles in the longest stretch with no purchase or boss victory.
        metrics[world + '/gap'] = max((e[2] - last[2] for last, e in
                                      transitions if e[1] == i), default=0)
    last_boss = last_pet = 0
    for time, _, _, kind, name in events:
        if kind == 'boss':
            metrics[f'boss/{name}'] = time - last_boss
            if name == 16:
                metrics['boss/14-to-16'] = metrics['boss/15'] + metrics['boss/16']
            last_boss = time
        elif kind == 'pet':
            metrics[f'pet/{name}'] = time - last_pet
            last_pet = time
        elif kind == 'research' and name.endswith('.unlock'):
            metrics[name] = time
    return metrics


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--samples', type=int, default=50)
    parser.add_argument('--efficiency', type=float, default=.85)
    parser.add_argument('--downtime', type=float, default=6)
    windows = parser.add_mutually_exclusive_group()
    windows.add_argument('--window', type=float, default=.87)
    windows.add_argument('--all-windows', action='store_true', help='Pool 30s, 26.1s and 22.2s raid thresholds')
    parser.add_argument('--bank', choices=('early', 'late', 'never'), default='early')
    args = parser.parse_args()
    if not (args.samples >= 1 and 0 < args.efficiency <= 1 and 0 < args.window <= 1
            and 0 <= args.downtime < math.inf):
        parser.error('Require positive samples, efficiency and window in (0, 1], and nonnegative finite downtime')
    failures = list(price_checks())
    print('Non-increasing prices:', len(failures))
    for pair in failures:
        print(*pair)
    if failures:
        raise SystemExit(1)
    thresholds = (1., .87, .74) if args.all_windows else (args.window,)
    shortages = []
    paths = [[route(first, seed, args.efficiency, args.downtime, threshold, args.bank, shortages)
              for threshold in thresholds for seed in range(1, args.samples + 1)] for first in (False, True)]
    runs = paths[0] + paths[1]
    print('Combined runs', len(runs), 'median minutes', round(median(r['finish'] for r in runs), 2),
          'space', round(median(r['space-to-egg'] for r in runs), 2))
    print('165-195 min', sum(165 <= r['finish'] <= 195 for r in runs),
          '20-30 min in space', sum(20 <= r['space-to-egg'] <= 30 for r in runs))
    print('Consecutive boss fights (%)', {k.split('/')[1]: round(100 * sum(r[k] for r in runs) / len(runs), 1)
                                          for k in runs[0] if k.startswith('consecutive/')})
    print('Highest available gem | fields | median topaz balance | limiting gem (%)', *GEMS)
    for tier, gem in enumerate(GEMS):
        rows = [(blocked, balance) for source, blocked, balance in shortages if source == tier]
        if rows:
            blockers, topaz = zip(*rows)
            print(gem, len(rows), median(topaz),
                  *(round(100 * blockers.count(k) / len(rows), 1) for k in range(len(GEMS))))
    print('metric (boss/pet = interval, unlock = elapsed) | research first p50 p90 | pets first p50 p90')
    for key in paths[0][0]:
        if key.startswith('consecutive/'):
            continue
        values = [sorted(run[key] for run in path) for path in paths]
        print(key, *('%.2f %.2f' % (median(v), v[(9 * len(v) - 1) // 10]) for v in values))
