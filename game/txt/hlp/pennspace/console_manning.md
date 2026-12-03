---
topics: [SPACE_OPERATOR, SPACE_OPERATOR_MODE, SPACE_MANNING, SPACE_MANNING_MODE]
---

# console manning

When a player mans a console, both objects record it. The attributes are visual, so `get()` and examine can see them. They are removed when the player unmans the console.

On the console:

`SPACE_OPERATOR` is the player dbref, such as `#8`.

`SPACE_OPERATOR_MODE` is the mode, such as `helm`.

On the player:

`SPACE_MANNING` is the console dbref.

`SPACE_MANNING_MODE` is the mode.

The confirmation that the player unmanned the console is sent while they can still hear that console. After that line, they are no longer its operator.
