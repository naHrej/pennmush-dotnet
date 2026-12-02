---
topics: ["@SPACE", "@SPACE/CREATE", "@SPACE/CONSOLE", "@SPACE/DESTROY", "@SPACE/LIST", "@SPACE/SYSTEMS", "@SPACE/BLUEPRINTS", "@SPACE/TELEPORT", "@SPACE/POPULATE", "@SPACE/SEED"]
---

`@space` is the wizard command for commissioning starships and binding the consoles players use to fly them. You need the WIZARD flag. `@space` by itself prints a one-line reminder of the switches.

**Commission a ship**

`@space/create <ship name>=<class>` creates two objects: a room called "<ship name> - Bridge", and a thing called "<ship name> - Ship Zone" that the bridge is zoned to. The ship is commissioned in the Sol system. The reply gives you the zone dbref, the bridge dbref, and the ship id.

The class is Galaxy, Defiant, BirdOfPrey, Shuttle, or Starbase. `@space/blueprints` lists those classes with hull, shields, turn rate, and a short description. Leave the class off and the ship is a Galaxy.

    @space/create USS Enterprise=Galaxy

**Bind a console**

`@space/console` does not create the console object. Create a thing, put it in a room that already belongs to the ship, then bind that thing. The bridge created with the ship is such a room.

    @create Helm
    @tel Helm=#<bridge>
    @space/console <ship>=<console>/<mode>

`<ship>` is the ship's name or its ship id. `<console>` is the thing's dbref, written like #42. `<mode>` is the station a player will man, such as helm, tactical, or engineering. One console can offer several modes, separated by commas:

    @space/console USS Enterprise=#42/helm,tactical

The console's room must be aboard that ship, and a console can belong to only one ship.

**The other switches**

`@space/list` shows every commissioned ship: a short id, its class, star system, position, speed, shields, and hull.

`@space/destroy <ship id>` removes the ship from space. Use the id from the creation message or from `@space/list`. The bridge room and the zone thing are left behind.

`@space/teleport <ship id>=<x>,<y>,<z>` moves the ship to those coordinates in its current star system. `@space/teleport <ship id>=<system>` sends it to another star system, such as Vulcan.

`@space/systems` with no argument lists the star systems nearest Sol. `@space/systems <name>` describes one system, or a short list when several names match. A quadrant or a sector works the same way, for example alpha.

`@space/populate` and `@space/seed` add planets and other bodies. With no argument, or with all, every system is filled in. A name fills in the systems that match.

**See also:** `space`
