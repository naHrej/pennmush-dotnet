---
topics: [space_console_mogrifier, CONSOLEFORMAT]
---

# space_console_mogrifier

`space_console_mogrifier <dbref>`

Set in `mush.cnf`, or with `@config/set space_console_mogrifier=#dbref`. Default is `#-1`. The value is the object's dbref, not its name.

The object formats console messages on the text screen. The crew action log does not use this attribute. That log names a console only when someone at that console did the action, and it puts a player's name in front of the message only when a player did it.

When `space_console_mogrifier` is a valid object, each player who would see the line evaluates `CONSOLEFORMAT` on that object and its parents. `%!` is the mogrifier. `%#` is the player reading the line.

A missing attribute keeps the built-in line. An empty result sends nothing. A result may contain more than one line.

`CONSOLEFORMAT`:

`%0` is the console name. It is empty when the alert did not come from a console someone is manning.

`%1` is the console mode, such as `helm` or `science`.

`%2` is the crew dbref, or `#-1` when no one did it.

`%3` is the crew name. It is empty when `%2` is `#-1`.

`%4` is the message, without a station tag and without a name in front.

`%5` is the console dbref, or `#-1` when `%0` is empty.

The built-in line is `[Mode]`, then the crew name when a player did it, then the message. When no player did it, the name is left out.

Square brackets in the attribute are function calls. `{[}` and `{]}` put brackets into the line.

`&CONSOLEFORMAT #dbref={[}%1{]} %4`
