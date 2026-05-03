# Gel Standard Library

Everything below is registered into the global scope by `Stdlib.Register` and
is callable from any Gel script.

## Output

| Call | Description |
|---|---|
| `print(...)` | Print arguments separated by spaces, then newline. |
| `print.line(...)` | Same as `print`. |
| `print.write(...)` | Print without a trailing newline. |
| `print.log(...)` | Append the message to `gel.log` in the current directory. |

## Input

See [`input-system.md`](input-system.md). Summary:

`input`, `input.line`, `input.number`, `input.int`, `input.bool`,
`input.confirm`, `input.key`, `input.keyDown`, `input.keyPressed`,
`input.keyReleased`, `input.axis`, `input.pointer.x` / `.y` / `.dx` / `.dy`.

## Math

`sqrt`, `abs`, `floor`, `ceil`, `round`, `clamp(v, lo, hi)`, `min(a, b)`,
`max(a, b)`, `sin`, `cos`, `tan` (degrees), `log`, `pow(base, exp)`, `rem(a, b)`,
`percent(p, of)`, `range(n)`, `range(lo, hi)`, `random()`, `random(n)`,
`random(lo, hi)`, `pi`, `euler`.

## Text (`txt.*`)

`length`, `split(sep)`, `trim`, `upper`, `lower`, `replace(from, to)`,
`contains(sub)`, `starts(prefix)`, `ends(suffix)`.

## Files

`file.read(path)`, `file.write(path, content)`, `file.append(path, content)`,
`file.delete(path)`, `file.exists(path)`, `file.list(dir)`,
`dir.create(path)`, `dir.exists(path)`.

## Process & OS

`env.get(name)`, `env.set(name, val)`, `os.name`, `os.user`, `os.cwd`,
`os.args`, `process.exec(cmd, args?)`, `process.shell(line)`.

## Time

`time.now()` (ms since unix epoch), `time.sleep(ms)`, `time.iso()`.

## Conversion / introspection

| Call | Returns |
|---|---|
| `typeof(v)` | `"int"`, `"decimal"`, `"txt"`, `"bool"`, `"array"`, `"group"`, `"func"`, `"none"`. |
| `convert(v, "int" \| "decimal" \| "txt" \| "bool")` | Best-effort coercion. |

## Control

| Call | Effect |
|---|---|
| `quit("reason")` | Cleanly stop the script (sets the optional reason). |
| `crash("reason")` | Same, statement form. |
