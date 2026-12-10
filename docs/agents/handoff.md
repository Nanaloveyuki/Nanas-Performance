# Maintainer handoff

Use this page for current status and the next investigation. Build, deployment, and review instructions are in the [development guide](../../DEVELOPMENT.md).

## Current status

- This is a RimWorld 1.7 mod. The [player README](../../README.md) lists the shipped optimizations, including the Toddlers Addon carried-sleep option.
- The [phase-one profiling snapshot](archive/phase1-carbon-gate.md) did not meet the `0.10%` tick-share threshold. Do not interpret it as an FPS result or a measurement of every mod. Verify which patch owners actually installed in the tested load order.
- Little Playgrounds has no proven safe early exit for its active rider pose checks. The narrower faction-roster experiment was not worth shipping. The Universal Lift Structure cache-filter experiment had no stable gain. For UF Light Industries, the upstream settings can already skip implant-holder searching while preserving full-auto eligibility, at the cost of losing projection benefits. No patch was added for these three mods.

## When work resumes

Pick one already reproduced hotspot, such as `MapComponent_Opossum` in Ratkin Gene Expansion or one of the individual Visceral Anatomy callbacks. Confirm the actual consumer and existing feature switches before proposing a change. Revisit the deferred paths only when new evidence changes the decision.

Read detailed old investigations with `git show d996f74:docs/agents/batch-42.md`, substituting the batch filename needed. Use the [development guide's archive index](../../DEVELOPMENT.md#historical-records) for the retained validation snapshots.
