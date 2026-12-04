# HASA Lab pilot (one section, Phase 13)

**Goal:** run HASA Lab for real with one class, in the lab, before the whole department uses it: find what breaks with 30–40 students, the school network and real habits, and hear from teachers and students.

**Before the pilot:** the lockdown trial (`docs/Lockdown-Trial.md`) has passed on a lab PC.

## One week before

- [ ] **Teacher PC:** install SQL Server Express (free), then HASA Console (`HASA-Console-Setup\setup.cmd`). First run: create the database, the first teacher account, the lab name.
- [ ] **Student PCs:** install HASA Student on every PC with the lab secret and the teacher PC's name:
      `setup.cmd /quiet LABSECRET=<secret> HUBIP=<teacher PC>` (as administrator; can run from a shared folder or USB drive).
- [ ] Student Windows accounts are **standard users** on every PC.
- [ ] **Section:** create it in HASA Console, import the class list (CSV), open enrollment.
- [ ] **Seat map:** with two or three PCs joined, *Arrange seats…* to match the room.
- [ ] **Activity:** 3–4 problems the class has already met (warm-up level), **ungraded**, 60 minutes, *On Accepted* shield.
- [ ] **Dry run with 2–3 PCs:** join, run, submit, lock, collect code, end. Note how long joining takes.
- [ ] Print the projector PIN instructions and a one-page "How to register" for students.
- [ ] Decide the backup plan if HASA Hub is down (paper exercise or the usual tools).

## On the day

| When | What | Watch for |
|---|---|---|
| −30 min | Start HASA Console; check the Hub address shown; turn on all PCs. | Every PC shows *Hub found* in HASA Student. |
| Start | Students register (first time only) and sign in; teacher approves anyone not on the list. | Registration problems, forgotten passwords (reset in *Sections*). |
| +10 min | Start the session, show the PIN on the projector. | All tiles *Online* and *locked down*; any *not locked down* PC. |
| During | Teach as usual; use the live view, Focus Wall, messages, lock. | Slow verdicts (judging queue), tiles not updating, false *Blocked app*. |
| End −5 min | *+5 min* if needed; *Collect everyone's code*. | Every student's last code judged. |
| End | *End session*. | Every PC released at once. |
| After | *Results*: export CSV. Collect `Guard\data\guard.log` from 3–4 PCs. | Missing submissions, odd scores. |

**If anything goes wrong with lockdown:** *Emergency release all*; for a PC that can't be reached, *Show* the unlock code and type it on that PC; as a last resort, PCs release themselves 3 minutes after losing HASA Hub.

## Feedback (5 minutes at the end)

Students (anonymous, 1–5 plus one line):
1. Joining the session was easy.
2. Run and Submit results were clear.
3. The full-screen lockdown got in my way (what did you need?).
4. The Privacy Shield after solving was fine.
5. One thing to change.

Teacher (written after the class):
1. What did you look at most (seat map, live view, Focus Wall, feed)?
2. What did you need that wasn't there?
3. Anything slow or confusing? Any moment you didn't trust what you saw?
4. Would you use it for a graded activity next week?

## Go / no-go for the whole lab

- No PC stayed locked after a session or an emergency release.
- Every submission was judged; no lost code.
- Joining took under 5 minutes for the whole class.
- The teacher would use it for a graded activity.

Then: fix what the pilot found, run one **graded** activity with the same section, and roll out to the other sections.
