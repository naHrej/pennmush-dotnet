---
topics: [ZONE()]
---

zone(<object>[, <new zone>])

Returns the zone around <object>, or #-1 when that place has no zone.

A room returns its own zone. A player or thing returns the zone of its location. An exit returns the zone of the room it appears in.

You must be able to examine the object; if you can't, zone() returns #-1.

If a <new zone> is given, zone() attempts to change the zone of <object> to <new zone> first - see help @chzone for details.

**See also:** @chzone, zfun(), zwho(), zemit() ZONES
