A `Student` **is a** `Person` and a `Teacher` **is a** `Person`. With **inheritance**, `Person` holds what all people share (name, age, `introduce()`, `birthday()`) and the subclasses add only what is new.

## Your task
1. Finish `Person(name, age)`:
   - `introduce()` returns `Hi, I'm <name>, <age> years old.`
   - `birthday()` adds 1 to the age.
2. Finish `Student(name, age, course, yearLevel)`, a subclass of `Person`. It passes `name` and `age` to `Person`'s constructor (already written for you) and stores only the course and year level.
   - `study()` returns `<name> is studying <course>.`
   - `promote()`: if `yearLevel < 4`, adds 1 and returns `true`; otherwise returns `false`.
3. Finish `Teacher(name, age, subject)`, a subclass of `Person`:
   - `teach()` returns `<name> teaches <subject>.`

Don't copy `name`, `age`, `introduce()` or `birthday()` into the subclasses: they are **inherited**. Where `Person`'s fields are private, a subclass reads them through the inherited getters.

| Language | Inherits with | Calls the parent constructor |
|---|---|---|
| Java | `extends Person` | `super(name, age);` |
| C# | `: Person` | `: base(name, age)` |
| C++ | `: public Person` | `: Person(name, age)` |
| Python | `class Student(Person)` | `super().__init__(name, age)` |
| PHP | `extends Person` | `parent::__construct($name, $age);` |
| JavaScript | `extends Person` | `super(name, age);` |

> **Names in your language:** C# uses PascalCase methods and properties (`Introduce()`, `YearLevel`). Python uses snake_case (`year_level`).

## Input (read by the hidden program)
- Line 1: `Q`
- Next `Q` lines, one of:
  - `person name|age`
  - `student name|age|course|year`
  - `teacher name|age|subject`
  - `promote K` (the K-th person created, always a student)
  - `birthday`

## Output (printed by the hidden program)
- A new person: `introduce()`, then `study()` for a student or `teach()` for a teacher.
- `promote K`: `<name> is now in year <y>` or `<name> is ready to graduate`.
- `birthday`: calls `birthday()` on **everyone** (through `Person` references), then prints `Ages: <name> <age>, …`.

## Example
Input:
```
5
student Ana Reyes|18|BSIT|3
teacher Mr. Santos|41|Java
promote 1
promote 1
birthday
```
Output:
```
Hi, I'm Ana Reyes, 18 years old.
Ana Reyes is studying BSIT.
Hi, I'm Mr. Santos, 41 years old.
Mr. Santos teaches Java.
Ana Reyes is now in year 4
Ana Reyes is ready to graduate
Ages: Ana Reyes 19, Mr. Santos 42
```
