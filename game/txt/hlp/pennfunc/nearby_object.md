---
topics: [NEARBY OBJECT]
---

A nearby object is a way to name something the enactor can see.

It accepts a dbref, `me`, `here`, or a name. The name matches something the viewpoint is carrying, something in the same room, an exit in that room, or the room itself. A partial name is enough. A function that has already evaluated to a dbref works too, because the dbref is what this sees. The viewpoint defaults to the enactor.

This is the same search locate() does when its third argument is left off. If nothing matches, the result is `#-1`. If more than one thing matches, the result is `#-2`.

**See also:** locate(), displayname()
