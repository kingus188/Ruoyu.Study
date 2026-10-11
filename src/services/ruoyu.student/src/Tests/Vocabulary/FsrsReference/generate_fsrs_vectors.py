"""Generate fixed FSRS-6 reference vectors for the C# FsrsScheduler tests.

Reference implementation: py-fsrs (MIT) pinned to 6.3.2 (FSRS-6, 21 default
weights). The scheduler is created with the settings the Vocabulary Learning
context uses in production: default weights, desired_retention 0.9, learning
steps [1m, 10m], relearning steps [10m], maximum interval 36500 days and
fuzzing disabled, so every vector is deterministic.

Each vector stores the full card state before the review, the rating, the UTC
review datetime, and the full expected card state after the review (as produced
by Scheduler.review_card). `reps`/`lapses` are derived by this script with the
Vocabulary Learning semantics (reps = review count, lapses increments when a
Review-state card is rated Again) because py-fsrs does not track them.

Regenerate with:

    python3 -m venv .venv && .venv/bin/pip install fsrs==6.3.2
    .venv/bin/python generate_fsrs_vectors.py > fsrs_vectors.json

Output is written to stdout; the committed fsrs_vectors.json is the test
fixture consumed by FsrsSchedulerTests with a 1e-6 tolerance.
"""

import json
from copy import deepcopy
from datetime import datetime, timedelta, timezone

from fsrs import Card, Rating, Scheduler

BASE = datetime(2026, 1, 1, tzinfo=timezone.utc)
MINUTE = timedelta(minutes=1)
HOUR = timedelta(hours=1)
DAY = timedelta(days=1)


def scheduler() -> Scheduler:
    return Scheduler(
        desired_retention=0.9,
        learning_steps=(timedelta(minutes=1), timedelta(minutes=10)),
        relearning_steps=(timedelta(minutes=10),),
        maximum_interval=36500,
        enable_fuzzing=False,
    )


# Each sequence is a list of (Rating, offset-from-previous-review). The first
# offset is measured from BASE; the card is new at the start of a sequence.
SEQUENCES = [
    ("new_first_again", [(Rating.Again, timedelta(0))]),
    ("new_first_hard", [(Rating.Hard, timedelta(0))]),
    ("new_first_good", [(Rating.Good, timedelta(0))]),
    ("new_first_easy", [(Rating.Easy, timedelta(0))]),
    (
        # The sequence named in the issue: new card rated Good/Good/Again/Hard.
        "good_good_again_hard",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 1 * MINUTE),
            (Rating.Again, 10 * MINUTE),
            (Rating.Hard, 1 * MINUTE),
        ],
    ),
    (
        "good_good_again_hard_good_good",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 1 * MINUTE),
            (Rating.Again, 10 * MINUTE),
            (Rating.Hard, 1 * MINUTE),
            (Rating.Good, 15 * MINUTE),
            (Rating.Good, 5 * DAY),
        ],
    ),
    (
        # Cross-day review while still in Learning: the long-term stability
        # branch runs with retrievability computed from elapsed days.
        "cross_day_learning",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 2 * DAY),
            (Rating.Hard, 10 * MINUTE),
            (Rating.Good, 1 * DAY),
        ],
    ),
    (
        # Same-day short-term stability updates after reaching Review.
        "same_day_short_term_review",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 1 * MINUTE),
            (Rating.Hard, 30 * MINUTE),
            (Rating.Good, 2 * HOUR),
            (Rating.Again, 90 * MINUTE),
        ],
    ),
    (
        "long_intervals",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 1 * MINUTE),
            (Rating.Good, 10 * MINUTE),
            (Rating.Good, 3 * DAY),
            (Rating.Good, 10 * DAY),
            (Rating.Hard, 30 * DAY),
            (Rating.Good, 60 * DAY),
            (Rating.Good, 120 * DAY),
        ],
    ),
    (
        # A lapse after long-term growth, then recovery out of Relearning.
        "lapse_after_long_stability",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 1 * MINUTE),
            (Rating.Good, 10 * MINUTE),
            (Rating.Good, 45 * DAY),
            (Rating.Again, 5 * DAY),
            (Rating.Good, 10 * MINUTE),
            (Rating.Good, 20 * DAY),
        ],
    ),
    (
        "again_again_good_good",
        [
            (Rating.Again, timedelta(0)),
            (Rating.Again, 1 * MINUTE),
            (Rating.Good, 1 * MINUTE),
            (Rating.Good, 10 * MINUTE),
            (Rating.Hard, 2 * DAY),
        ],
    ),
    (
        "easy_then_reviews",
        [
            (Rating.Easy, timedelta(0)),
            (Rating.Hard, 1 * DAY),
            (Rating.Good, 6 * DAY),
        ],
    ),
    (
        "hard_first_step_mix",
        [
            (Rating.Hard, timedelta(0)),
            (Rating.Good, 6 * MINUTE),
            (Rating.Again, 10 * MINUTE),
            (Rating.Good, 1 * MINUTE),
            (Rating.Good, 10 * MINUTE),
            (Rating.Good, 5 * DAY),
            (Rating.Again, 15 * DAY),
        ],
    ),
    (
        "relearning_again_loop",
        [
            (Rating.Good, timedelta(0)),
            (Rating.Good, 1 * MINUTE),
            (Rating.Again, 10 * MINUTE),
            (Rating.Again, 10 * MINUTE),
            (Rating.Hard, 10 * MINUTE),
            (Rating.Good, 15 * MINUTE),
            (Rating.Good, 25 * DAY),
        ],
    ),
]


def main() -> None:
    fsrs = scheduler()
    cases = []
    for name, steps in SEQUENCES:
        # Fixed card_id keeps regeneration byte-stable; py-fsrs ignores it in
        # scheduling and the C# tests do not read it.
        card = Card(card_id=1, due=BASE)
        review_at = BASE
        reps = 0
        lapses = 0
        for index, (rating, offset) in enumerate(steps):
            review_at = review_at + offset
            before = card.to_dict()
            previous_state = card.state.value
            card, _ = fsrs.review_card(card, rating, review_datetime=review_at)
            expected = card.to_dict()
            reps += 1
            if previous_state == 2 and rating == Rating.Again:
                lapses += 1
            expected["reps"] = reps
            expected["lapses"] = lapses
            cases.append(
                {
                    "name": f"{name}[{index}]",
                    "rating": rating.value,
                    "review_datetime": review_at.isoformat(),
                    "card": deepcopy(before),
                    "expected": expected,
                }
            )

    document = {
        "generator": {
            "library": "py-fsrs",
            "version": "6.3.2",
            "command": "python3 generate_fsrs_vectors.py > fsrs_vectors.json",
            "scheduler": fsrs.to_dict(),
        },
        "cases": cases,
    }
    print(json.dumps(document, indent=1))


if __name__ == "__main__":
    main()
