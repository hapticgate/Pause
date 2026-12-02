#!/usr/bin/env python3
"""Rebuild a CI suite-time table from the Unity logs of one all-suites run.

  gh run download <run id> --repo Wintersina/Pause -D /tmp/run
  python3 -I scripts/tools/ci_suite_times.py /tmp/run > scripts/ci-suite-times.txt        # a gate-lane run
  python3 -I scripts/tools/ci_suite_times.py /tmp/run > scripts/ci-suite-times-full.txt   # a full=true run

Reads every unity.log under the given paths and prints "Suite seconds" (sorted by name) from
the runner's "[ALL] <suite>: PASS|FAIL (..) (12.3s, 2400 MB)" lines. ci_plan.py balances the
shards with these tables.
"""
import os, re, sys

LINE = re.compile(r"^\[ALL\] ([A-Za-z0-9_]+): (?:PASS|FAIL \(\d+\)) \(([0-9.]+)s")


def logs(paths):
    for p in paths:
        if os.path.isfile(p):
            yield p
        for base, _, fns in os.walk(p):
            for fn in fns:
                if fn == "unity.log":
                    yield os.path.join(base, fn)


def main():
    times = {}
    for path in logs(sys.argv[1:]):
        with open(path, encoding="utf-8", errors="replace") as f:
            for line in f:
                m = LINE.match(line)
                if m:
                    times[m.group(1)] = float(m.group(2))
    if not times:
        sys.exit("no '[ALL] <suite>: PASS' lines found under: " + " ".join(sys.argv[1:]))
    for name in sorted(times):
        print(f"{name} {times[name]:.1f}")


if __name__ == "__main__":
    main()
