"""Validate a credential-free PostgreSQL capacity plan before starting replicas."""
import argparse
from collections import Counter
import json
from pathlib import Path

PRIVATE = {"Studia", "TeacherPortal", "Exercita", "Quaestura", "Doctheca"}
CONNECTIONS = {
    "Emenda": "ConnectionStrings__Emenda",
    "Lexarbor": "ConnectionStrings__Default",
    "StructaDoc": "Database__ConnectionString",
    "SignaCore": "Database__ConnectionString",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def unique(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs), "Duplicate JSON field")
    return result


def number(value, low=0):
    require(type(value) is int and low <= value <= 999999999, "Invalid capacity")
    return value


def plan(config):
    require(isinstance(config, dict) and set(config) == {
        "max_connections", "reserved", "other", "roles", "services"
    }, "Check top-level fields")
    budget = (number(config["max_connections"], 1) - number(config["reserved"])
              - number(config["other"]))
    roles, services = config["roles"], config["services"]
    require(isinstance(roles, dict) and roles, "Role budgets required")
    require(isinstance(services, dict) and set(services) == PRIVATE.union(CONNECTIONS),
            "Include each PostgreSQL service exactly once")
    totals = Counter()
    result = {}
    for name, item in services.items():
        require(isinstance(item, dict) and set(item) - {"idle"} == {
            "role", "replicas", "surge", "pools", "minimum", "maximum", "pooling"
        }, f"{name} has missing or unknown fields")
        role = item["role"]
        require(isinstance(role, str) and role and role in roles, f"{name} needs a role budget")
        require(item["pooling"] is True, f"{name} cannot be capped with pooling disabled")
        low, high = number(item["minimum"]), number(item["maximum"], 1)
        require(low <= high, f"{name} minimum exceeds maximum")
        copies = number(item["replicas"], 1) * number(item["pools"], 1)
        peak = copies + number(item["surge"]) * item["pools"]
        totals[role] += peak * high
        settings = ({"Database__Pool__MaximumSize": high, "Database__Pool__MinimumSize": low,
                     "Database__ApplicationName": name}
                    if name in PRIVATE else
                    {"merge_into": CONNECTIONS[name],
                     "options": f"Pooling=true;Maximum Pool Size={high};Minimum Pool Size={low};Application Name={name}"})
        if "idle" in item:
            policy = item["idle"]
            require(isinstance(policy, dict) and set(policy) == {"lifetime_seconds", "prune_seconds"},
                    f"{name} needs both idle settings")
            lifetime = number(policy["lifetime_seconds"], 1)
            prune = number(policy["prune_seconds"], 1)
            require(prune <= lifetime, f"{name} idle lifetime is below the pruning interval")
            if name in PRIVATE:
                settings["Database__Pool__IdleLifetimeSeconds"] = lifetime
                settings["Database__Pool__PruningIntervalSeconds"] = prune
            else:
                settings["options"] += (f";Connection Idle Lifetime={lifetime}"
                                        f";Connection Pruning Interval={prune}")
        result[name] = dict(normal=copies * high, rollout=peak * high, settings=settings)
    require(set(roles) == set(totals), "Unused role budget")
    for role, count in totals.items():
        require(count <= number(roles[role], 1), "Rollout exceeds role budget")
    total = sum(totals.values())
    require(total <= budget, f"Rollout needs {total} sessions but only {budget} available")
    return dict(normal=sum(row["normal"] for row in result.values()), rollout=total,
                available=budget, spare=budget - total, services=result)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("profile", type=Path)
    parser.add_argument("--env", choices=sorted(PRIVATE), help="Print one service's Docker env entries")
    args = parser.parse_args()
    try:
        result = plan(json.loads(args.profile.read_text(encoding="utf-8"), object_pairs_hook=unique))
    except (OSError, ValueError) as error:
        parser.error(str(error))
    if args.env:
        for key, value in result["services"][args.env]["settings"].items():
            print(f"{key}={value}")
    else:
        print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
