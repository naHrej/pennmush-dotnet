---
topics: ["SPACE", "SPACE CONSOLE"]
---

`space` is the command a player uses to fly and fight a starship. You have to be in a room aboard the ship, such as its bridge, or already manning one of its consoles. The `space()` function is a different topic: that one only prints blank spaces.

`space` by itself lists the commands. Before you man a console, the only ones available are `man`, `unman`, and `status`.

**Take a station**

A wizard first binds consoles with `@space/console`. Each console offers one or more modes. Stand in the console's room and choose a mode:

    space man <mode>

`space man helm` takes the helm. You can man only one console at a time. Using `space man` again with another mode that this console offers switches the station. `space unman` lets go of it.

**Helm**

`space heading <yaw> <pitch>` turns the ship. Yaw runs from 0 to 360. Pitch runs from -90 to 90, and it stays level if you leave it off.

`space speed <fraction>` sets impulse. 0 is stopped and 1 is full impulse. `space warp <factor>` engages the warp drive, from 0 through 9.99. `space stop` orders every engine to stop.

`space maneuver intercept`, `evade`, or `parallel` follows another ship. Name the contact after the word, or use `off` to stop maneuvering. `space autopilot layin <x> <y> <z>` stores a waypoint. A warp factor and a name can follow the coordinates. `space autopilot engage` follows them, `disengage` stops, and `clear` deletes them.

`space doors docking open`, and the same with `landing` and `close`, opens or closes those doors. `space dock <ship>` docks with another ship. `space undock`, `space land`, `space launch`, and `space enter` finish leaving, landing, launching, and going aboard.

**Tactical**

`space shields up` raises the shields, and `space shields down` lowers them. `space lock <target>` locks sensors on a contact by name or id. `space unlock` clears that lock. `space target` chooses a subsystem on the locked ship. `space freq` sets the weapon frequency. `space fire beam` and `space fire torpedo` shoot at the locked target, or at a target you name after the weapon.

`space contacts` and `space scan` list what the sensors can see. `space sensors` shows the sensor suite. `space cloak on` and `space cloak off` raise or drop the cloak, and `space cloak freq` tunes it. `space iff` sets the identification frequency.

`space ew mode <setting>` chooses electronic warfare: off, noise, deception, or velocity. `space ew power`, `space ew freq`, and `space ew bandwidth` tune the jammer. `space ew status` shows the suite, and `space ew rwr` lists threats painted on your ship.

`space tractor lock <target>` grabs another ship, and `space tractor release` lets go. `space transport <object>=<ship>` beams an object to another ship.

**Engineering and the ship**

`space power <channel>=<megawatts>` assigns power to a channel. `space power dept <department>=<megawatts>` assigns a whole department: Helm, Tactical, or Operations. `space power balance` spreads the power the ship has available.

`space reactor main on`, and the same with `aux` and `off`, starts or stops a reactor. `space reactor main throttle <fraction>` sets its output. `space repair <subsystem>` spends the repair pool on one system. `space refuel` and `space dump` move antimatter or deuterium.

`space status` shows condition, heading, speed, shields, hull, and power. `space borders` lists the borders the ship is inside. `space comms` tunes a frequency, listens, or sends a message on one.

**See also:** `@space`
