score(T, E, Score) :-
    task(T, _, _, Hours, _),
    skill_match(T, E, SkillMatch),
    remaining_capacity(E, Free),
    deadline_remaining(T, E, DeadlineFree),

    Capacity is max(1, Free + Hours),
    Balance is max(0, Free / Capacity),

    DeadlineFactor is
        min(1, DeadlineFree / max(1, Hours * 2)),

    Score is
        SkillMatch * 0.60 +
        Balance * 0.25 +
        DeadlineFactor * 0.15.