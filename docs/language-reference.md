# The Gel Language Reference

Gel is dynamically typed, expression-based, and indentation-friendly (but
braces are also supported). A program is a sequence of statements; functions
named `main` or `start` are auto-invoked after the top-level runs.

---

## 1. Lexical structure

| | |
|---|---|
| Comments | `# everything to end of line` |
| Numbers  | `42`, `3.14` (no leading sign — that's a unary operator) |
| Strings  | `"double"` or `'single'`; backslash escapes `\n \t \r \\ \" \'` |
| Booleans | `true`, `false` |
| Null     | `null` |
| Identifiers | letters, digits, underscores; must start with letter / `_` |

Reserved keywords (cannot be used as variable names):

```
if  elif  else  while  for  each  in  do  loop
func  function  return  rtn  end  break  continue
import  include
var  int  float  double  str  txt  bool  boolean  dec  exact  ext
true  false  null  is  not  or  and
print  rem  percent  crash  input
```

---

## 2. Variables

```gel
# inferred
x = 10
greeting = "hi"

# explicit type
int    n = 42
str    s = "hello"
bool   b = true
dec    d = 3.14159

# var()-form (string-keyed name; rarely needed)
var(x, 5)
```

Assignment to an existing name updates in place. Assignment to a new name
declares it in the current scope.

---

## 3. Expressions

| Class | Operators (highest precedence first) |
|---|---|
| Postfix    | `f(x)`, `a[i]`, `a.b` |
| Unary      | `-x`, `!x`, `not(x)` |
| Power      | `^` |
| Mul / mod  | `*  /  %` |
| Add / sub  | `+  -` |
| Compare    | `<  >  <=  >=  ==  !=  is` (`is` ≡ `==`) |
| Logical    | `and` / `&&`, `or` / `||` |

Strings concatenate with `+` when either operand is a string.

Lists: `[1, 2, 3]`, indexed by `list[i]`, length via `list.length`.

Strings: indexed by `s[i]` (returns 1-char string), length via `s.length`.

---

## 4. Control flow

```gel
if x > 0 {
    print("positive")
} elif x == 0 {
    print("zero")
} else {
    print("negative")
}

# loops
while running {
    tick()
}

loop {
    # infinite — break out with `break`
    if done { break }
}

for each item in [1, 2, 3] {
    print(item)
}
```

`break` and `continue` work in `while`, `loop`, `for each`.

---

## 5. Functions

```gel
func add(a, b) {
    return a + b
}

# `start` (or `main`) is auto-invoked after top-level
func start() {
    print(add(2, 3))
}
```

Functions are values and capture their enclosing scope. Pass them like any
other value:

```gel
func twice(f, x) { return f(f(x)) }

func inc(n) { return n + 1 }

print(twice(inc, 5))    # 7
```

---

## 6. Crashes

`crash("reason")` aborts the script. Catch is intentionally absent — Gel
treats unrecoverable conditions as the host's problem.

---

## 7. Imports

```gel
import "other.gel"     # currently a no-op for the interpreter; reserved for future use
```

The compiler emits these as `using <path>;` directives so generated C# can
reference real namespaces.

---

## 8. Built-ins

See [`stdlib.md`](stdlib.md) and [`input-system.md`](input-system.md) for the
full surface. The most common:

```
print(x, y, …)         output a line
input("prompt")        read a line of text
typeof(v)              "int" | "decimal" | "txt" | "bool" | "array" | …
range(n)               [0, 1, …, n-1]
sqrt / abs / floor / ceil / round / clamp / sin / cos / tan / pow / log / random
txt.length / txt.split / txt.upper / txt.lower / txt.trim / txt.replace / txt.contains
file.read / file.write / file.append / file.exists / file.list
time.now / time.sleep / time.iso
```
