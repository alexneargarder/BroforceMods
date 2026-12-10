# Improve Performance patches

- The startup asset queue patch never removes, reorders, starts or completes a queue item.
- Every patch here runs the original behavior while the setting or the mod is off, except the startup `StartLoad` prefix and transpiler.
