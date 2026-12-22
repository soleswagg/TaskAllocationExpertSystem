/*
 * Сотрудник неактивен.
 */
rejection(
    _,
    E,
    inactive
) :-
    \+ active(E).


/*
 * У сотрудника отсутствует требуемая компетенция.
 */
rejection(
    T,
    E,
    missing_skill
) :-
    skill_failure(
        T,
        E,
        missing_skill
    ).


/*
 * Компетенция есть, но её уровень недостаточен.
 */
rejection(
    T,
    E,
    insufficient_level
) :-
    skill_failure(
        T,
        E,
        insufficient_level
    ).


/*
 * Даже без учёта загрузки задача физически
 * не помещается в календарный интервал сотрудника.
 */
rejection(
    T,
    E,
    deadline_impossible
) :-
    active(E),

    skills_ok(
        T,
        E
    ),

    task(
        T,
        _,
        _,
        Hours,
        _
    ),

    task_capacity(
        T,
        E,
        Capacity
    ),

    Capacity < Hours.


/*
 * Существующая работа не мешала бы задаче,
 * но ранее выбранная пересекающаяся задача
 * заняла необходимую ёмкость.
 */
rejection(
    T,
    E,
    priority_conflict
) :-
    active(E),

    skills_ok(
        T,
        E
    ),

    task(
        T,
        _,
        _,
        Hours,
        _
    ),

    existing_deadline_remaining(
        T,
        E,
        ExistingRemaining
    ),

    ExistingRemaining >= Hours,

    deadline_remaining(
        T,
        E,
        Remaining
    ),

    Remaining < Hours.


/*
 * Ёмкость интервала задачи существует,
 * но уже занята существующей работой.
 */
rejection(
    T,
    E,
    insufficient_time
) :-
    active(E),

    skills_ok(
        T,
        E
    ),

    task(
        T,
        _,
        _,
        Hours,
        _
    ),

    task_capacity(
        T,
        E,
        Capacity
    ),

    Capacity >= Hours,

    existing_deadline_remaining(
        T,
        E,
        ExistingRemaining
    ),

    ExistingRemaining < Hours.


/*
 * Формирование списка причин для каждого сотрудника.
 */
rejections(
    T,
    Result
) :-
    findall(
        _{
            employee: E,
            reasons: Reasons
        },
        (
            employee(
                E,
                _
            ),

            findall(
                R,
                rejection(
                    T,
                    E,
                    R
                ),
                RawReasons
            ),

            sort(
                RawReasons,
                Reasons
            )
        ),
        Result
    ).


/*
 * JSON результата назначенной задачи.
 */
decision_json(
    T,
    E,
    Score,
    _{
        task: T,
        employee: E,
        score: Score,
        reasons: [
            skill_match,
            required_skill_levels_met,
            enough_capacity,
            deadline_feasible,
            selected
        ],
        rejections: Rejections
    }
) :-
    rejections(
        T,
        Rejections
    ).


/*
 * JSON результата неназначенной задачи.
 */
unassigned_json(
    T,
    Reason,
    _{
        task: T,
        employee: null,
        score: 0,
        reasons: [Reason],
        rejections: Rejections
    }
) :-
    rejections(
        T,
        Rejections
    ).