# The Upgrade Queue

The player decides when time stops. Level-ups and chests no longer stop it: they wait in one queue, the player drains it
while paused, and a boss kill drains what is left. Settings > Upgrade Queue (on by default, latched at run start). Off is
the old behaviour, except that the slow motion on a boss's death stays. Random Mode (docs/dust-levelup.md, picked in the
Space Dock) takes everything in flight; only the boss's vault waits, and plays as pages in the drain whatever the switch says.

## States

```
              level-up: flash, sound, +N          chest reaches the ship: shakes, shrinks into the icon
                     |                                          |
                     v                                          v
  FLYING  <----------------------------- QUEUE (levels, then chests, then vault) ------------------+
   | lift                                                                                          |
   v                                                                                               |
  PAUSED (row arms after 0.2 s) --tap a chip--> SESSION (cards / box opening + rewards) --done--> HOLD TO FLY
   |  touch off the row: fly on (blink as today)                                   (row again while items remain)
   v
  FLYING

  0 pauses + queue: lift --> FORCED HOLD (every touch is the row's) --tap a chip--> SESSION --> HOLD TO FLY

  boss killed --> SLOW MOTION (1 s, 0.2x) --> DRAIN: level choices, one after another > chests > vault > power-up beat
                                              --> HOLD TO FLY --> boss finishes breaking --> gateway / planetfall
  queue off: SLOW MOTION --> back to 1x
```

EVERY LEVEL-UP WAITS FOR THE PLAYER: its three cards are dealt when it is opened, on the squad as it is then, and one is
chosen. Nothing takes itself, so the row's +N is exactly the number of choices waiting (Random Mode is the exception: it
takes everything). In the drain the choices come straight after each other.

A CHEST OR VAULT IS ONE PAGE: the box breaks open and everything it holds is shown together; one tap collects it. It only
raises what the squad already has (docs/dust-levelup.md, "Elite chest and boss vault").

## Who owns time

| State | Time.timeScale set by | Value |
|---|---|---|
| Flying | moveBackGround (ResumeSlowMo after a freeze) | 1 |
| Paused, forced hold, session, drain, hold to fly | moveBackGround (ResumeSlowMo.Freeze) | 0 |
| Boss slow motion | moveBackGround, from BossSlowMo | 1 > 0.2 > 0 (drain) or 1 |

No second writer. The box pages and openings run on unscaled time.

## Touches

| Where / when | What it does |
|---|---|
| Paused, off the row (or row not armed yet) | exactly today: flies on, blinks, same frame |
| Short tap on a chip (<= 0.3 s, within 24 units) | opens it on release; the game never sees the finger |
| Held or dragged from a chip | becomes an ordinary flight press |
| Forced hold, anywhere but a chip | nothing |
| Cards | as today: tap chooses, swipe banishes, reroll; during the deal a tap only finishes it |
| Box opening / reward page | a tap speeds it up, one more collects the page |
| Slow motion | the finger steers; the press is free |
| Hold to fly | the next new press flies on, free |

## Pause accounting

A pause is spent on the resume press. Damage (boss share, Pause Line, x2 window) happens only on a paid press.

| Case | Pause spent | Damage / Exhale |
|---|---|---|
| Lift, fly on without taking | 1 (as today) | as today |
| Lift, take one or more items, fly on | 0 (once) | none; Exhale wind-up undone |
| Lift, open cards, reroll, take | reroll's own 1 only | none |
| 0 pauses, queue: lift, must take one, fly on | 0 (none to spend) | none |
| Perfect lift, fly on without taking | as today (lent pause returned) | as today |
| Perfect lift, take | 0; lent pause returned at once | none |
| Stasis free pause, take | 0; the stasis pause is kept | none |
| Boss slow motion / drain | 0 | none; ship cannot be hurt |

Nothing is farmable: the counter is never raised, an opened card must be chosen, and every forced hold costs an item.

## Death, revive, leaving

Queued items are lost with the run and a revive keeps them. A new run (replay, home) starts empty. A chest still flying
when a boss dies is banked into the drain.
