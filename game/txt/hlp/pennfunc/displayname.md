---
topics: [DISPLAYNAME()]
---

displayname(<nearby object>[, <viewpoint>])

displayname() returns the styled name of a nearby object, the same text namestyle() returns. The nearby object is found the way locate() finds it, searching from <viewpoint>. <viewpoint> defaults to the enactor.

When <viewpoint> controls that object, displayname() also adds the dbref and flag letters, in gray for a web client:

```text
    Helm(#42T)
```

A text client sees the same `(#dbrefFLAGS)` without the gray.

**See also:** namestyle(), flags(), controls(), NEARBY OBJECT
