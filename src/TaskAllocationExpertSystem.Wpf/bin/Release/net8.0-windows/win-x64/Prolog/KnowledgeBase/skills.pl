skill_failure(T, E, missing_skill) :-
    task_skill(T, S, _),
    \+ employee_skill(E, S, _).

skill_failure(T, E, insufficient_level) :-
    task_skill(T, S, Required),
    employee_skill(E, S, Level),
    Level < Required.

skills_ok(T, E) :-
    \+ skill_failure(T, E, _).

skill_match(T, E, Score) :-
    findall(
        Ratio,
        (
            task_skill(T, S, Required),
            employee_skill(E, S, Level),
            Ratio is Level / 5.0
        ),
        Ratios
    ),
    (
        Ratios = []
        ->
        Score = 1.0
        ;
        sum_list(Ratios, Sum),
        length(Ratios, Count),
        Score is Sum / Count
    ).