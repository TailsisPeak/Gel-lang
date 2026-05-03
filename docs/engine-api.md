# Gel — Game Engine API

Gel is a general-purpose scripting language, but it ships with a documented
**game-engine surface** so scripts written in `gel-lang` are portable across
hosts.  The standalone `gel` CLI implements the engine surface as inert
defaults; embedded hosts (the **AxionEngine** runtime, the **Silica Gel IDE**)
replace those defaults with real implementations.

This is the contract every Gel-aware host should implement.

---

## Lifecycle

A script attached to an in-engine object becomes a `Behavior` with three
optional entry points:

```gel
func start() {
    # called once, on the first frame
}

func loop() {
    # called every frame  (alias: `func update()`)
}

func fixed() {
    # called every fixed timestep — physics work belongs here
}
```

If a script declares no `start`/`loop`, top-level statements are run as the
body of `start()`.

---

## `transform`  —  this object's transform

| Gel expression                | C# equivalent                                |
| ----------------------------- | -------------------------------------------- |
| `transform.position`          | `this.Transform.Position`                    |
| `transform.rotation`          | `this.Transform.Rotation`                    |
| `transform.scale`             | `this.Transform.LocalScale`                  |
| `transform.eulerAngles`       | `this.Transform.EulerAngles`                 |
| `transform.localPosition`     | `this.Transform.LocalPosition`               |
| `transform.forward / right / up` | `Forward / Right / Up`                    |
| `transform.parent`            | `Parent`                                     |
| `transform.children`          | `Children`                                   |
| `transform.translate(x,y,z)`  | `Position += new Vector3(x,y,z)`             |
| `transform.rotate(x,y,z)`     | `EulerAngles += new Vector3(x,y,z)`          |
| `transform.setPosition(x,y,z)`| `Position = new Vector3(x,y,z)`              |
| `transform.setScale(x,y,z)`   | `LocalScale = new Vector3(x,y,z)`            |
| `transform.lookAt(target)`    | `LookAt(target)`                             |

```gel
func loop() {
    transform.translate(0, 0, -2 * time.delta)   # move forward 2 units/sec
    transform.rotate(0, 90 * time.delta, 0)      # spin around Y
}
```

---

## `gameObject` / `self`

| Expression               | Equivalent                       |
| ------------------------ | -------------------------------- |
| `gameObject.name`        | `this.GameObject.Name`           |
| `gameObject.active`      | `this.GameObject.Active`         |
| `gameObject.transform`   | `this.GameObject.Transform`      |
| `self`                   | `this`                           |

---

## `time`  —  engine clock

| Gel               | C#                          |
| ----------------- | --------------------------- |
| `time.delta`      | `Axion.Core.Time.DeltaTime` |
| `time.elapsed`    | `Time.ElapsedTime`          |
| `time.frame`      | `Time.FrameCount`           |
| `time.scale`      | `Time.TimeScale`            |
| `time.fixedDelta` | `Time.FixedDelta`           |

---

## `input`  —  keyboard, mouse, axes

The full `input.*` family is documented in [`input-system.md`](input-system.md).
Engine bindings:

| Gel                                | C#                                 |
| ---------------------------------- | ---------------------------------- |
| `input.keyDown("space")`           | `Input.GetKeyDown(Key.Space)`      |
| `input.keyPressed("a")`            | `Input.GetKeyDown(Key.A)`          |
| `input.keyReleased("escape")`      | `Input.GetKeyUp(Key.Escape)`       |
| `input.axis("Horizontal")`         | `Input.GetAxis("Horizontal")`      |
| `mouse.position`                   | `Input.MousePosition`              |
| `mouse.delta`                      | `Input.MouseDelta`                 |
| `mouse.scroll`                     | `Input.ScrollDelta`                |

---

## `scene`  —  the active scene

| Gel                       | C#                                                   |
| ------------------------- | ---------------------------------------------------- |
| `scene.find("Player")`    | `AxionApp.Instance.Scene.Find("Player")`             |
| `scene.create("Bullet")`  | `AxionApp.Instance.Scene.CreateGameObject("Bullet")` |
| `scene.remove(go)`        | `AxionApp.Instance.Scene.Remove(go)`                 |

Shortcuts: `find(name)`, `instantiate(name)`, `destroy(go)`.

---

## `random`  —  RNG

| Gel                       | C#                                       |
| ------------------------- | ---------------------------------------- |
| `random.value()`          | `(float)Random.Shared.NextDouble()`      |
| `random.range(a, b)`      | uniform float in `[a, b)`                |
| `random.int(a, b)`        | `Random.Shared.Next(a, b)`               |
| `random.sign()`           | `-1` or `+1`                             |

---

## `vec3` / `vec2`  —  constructors

```gel
v = vec3(0, 1, 0)
transform.position = vec3(0, 5, 0)
```

Generates `new System.Numerics.Vector3(...)` under the engine emitter; under
the standalone interpreter, returns a `{x, y, z}` group.

---

## `log`  —  engine console

```gel
log.info("hello")
log.warn("low fuel")
log.error("file missing")
```

Equivalent to `Axion.Core.Log.Info / Warn / Error`.

---

## Example  —  a complete script

```gel
# samples/spinner.gel
func start() {
    log.info("spinner ready on " + gameObject.name)
}

func loop() {
    transform.rotate(0, 90 * time.delta, 0)

    if input.keyDown("space") {
        transform.translate(0, 1, 0)
    }
}
```

Drop this on any GameObject in Axion.  The same file runs in the standalone
`gel` interpreter — all the engine calls become harmless no-ops there.
