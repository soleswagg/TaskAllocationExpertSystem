:- dynamic selected_employee/2.


/*
 * Допустимый кандидат:
 *
 * 1. сотрудник активен;
 * 2. все требуемые компетенции присутствуют;
 * 3. уровни компетенций достаточны;
 * 4. хватает ёмкости именно в интервале задачи;
 * 5. ранее выбранные пересекающиеся задачи
 *    также учитываются.
 */
candidate(T, E) :-
    task(
        T,
        _,
        _,
        Hours,
        _
    ),

    active(E),

    skills_ok(
        T,
        E
    ),

    fits(
        T,
        E,
        Hours
    ).


/*
 * Выбор кандидата с максимальной оценкой.
 */
choose_candidate(
    T,
    E,
    Score
) :-
    findall(
        Score0-E0,
        (
            candidate(
                T,
                E0
            ),

            score(
                T,
                E0,
                Score0
            )
        ),
        Candidates
    ),

    Candidates \= [],

    keysort(
        Candidates,
        Sorted
    ),

    last(
        Sorted,
        Score-E
    ),

    assertz(
        selected_employee(
            T,
            E
        )
    ).


/*
 * Последовательное назначение задач.
 *
 * Порядок определяется solve/1:
 * сначала приоритет,
 * затем дедлайн,
 * затем идентификатор.
 *
 * ВАЖНО:
 * здесь больше нет глобального изменения employee_used/2.
 *
 * Ёмкость следующей задачи проверяется через fits/3,
 * который учитывает только пересекающиеся интервалы.
 */
assign_tasks(
    [],
    []
).

assign_tasks(
    [T | Rest],
    Assigned
) :-
    (
        choose_candidate(
            T,
            E,
            Score
        )
        ->
        assign_tasks(
            Rest,
            RestAssigned
        ),

        Assigned =
            [
                T-E-Score
                |
                RestAssigned
            ]

        ;
        assign_tasks(
            Rest,
            Assigned
        )
    ).


/*
 * Объяснение результата для назначенной задачи.
 */
result_for_task(
    T,
    Assigned,
    Result
) :-
    member(
        T-E-Score,
        Assigned
    ),

    decision_json(
        T,
        E,
        Score,
        Result
    ),

    !.


/*
 * Объяснение результата для неназначенной задачи.
 */
result_for_task(
    T,
    _,
    Result
) :-
    task(
        T,
        _,
        _,
        _,
        _
    ),

    unassigned_reason(
        T,
        Reason
    ),

    unassigned_json(
        T,
        Reason,
        Result
    ).


/*
 * ---------------------------------------------------------
 * Причина невозможности назначения.
 * ---------------------------------------------------------
 *
 * Сначала проверяем отсутствие подходящего
 * сотрудника по компетенциям.
 */
unassigned_reason(
    T,
    no_candidate
) :-
    \+ candidate_skill_only(T),
    !.


/*
 * Если даже при полном отсутствии текущей загрузки
 * сотрудник не располагает достаточной ёмкостью
 * в интервале задачи.
 */
unassigned_reason(
    T,
    deadline_impossible
) :-
    task(
        T,
        _,
        _,
        Hours,
        _
    ),

    \+ (
        employee(E, _),
        active(E),
        skills_ok(T, E),
        task_capacity(
            T,
            E,
            Capacity
        ),
        Capacity >= Hours
    ),

    !.


/*
 * Если существующая работа сама по себе ещё позволяла
 * выполнить задачу, но ранее выбранная пересекающаяся
 * задача заняла оставшуюся ёмкость.
 */
unassigned_reason(
    T,
    priority_conflict
) :-
    task(
        T,
        _,
        _,
        Hours,
        _
    ),

    (
        employee(E, _),
        active(E),
        skills_ok(T, E),

        existing_deadline_remaining(
            T,
            E,
            ExistingRemaining
        ),

        ExistingRemaining >= Hours
    ),

    !.


/*
 * Ёмкость интервала существует,
 * но уже занята существующей работой.
 */
unassigned_reason(
    T,
    insufficient_time
) :-
    task(
        T,
        _,
        _,
        _,
        _
    ),

    candidate_skill_only(T),

    !.


/*
 * Есть хотя бы один активный сотрудник
 * со всеми необходимыми компетенциями.
 */
candidate_skill_only(T) :-
    employee(
        E,
        _
    ),

    active(E),

    skills_ok(
        T,
        E
    ).


/*
 * ---------------------------------------------------------
 * Основной алгоритм.
 * ---------------------------------------------------------
 *
 * Используется намеренно упрощённая последовательная
 * модель без DFS-лимитов, SearchSeconds, MaxNodes,
 * настраиваемых весов и сложного календарного перебора.
 */
solve(Result) :-
    retractall(
        selected_employee(
            _,
            _
        )
    ),

    findall(
        Key-T,
        (
            task(
                T,
                _,
                Deadline,
                _,
                Priority
            ),

            NegativePriority is
                -Priority,

            Key =
                key(
                    NegativePriority,
                    Deadline,
                    T
                )
        ),
        Pairs
    ),

    keysort(
        Pairs,
        SortedPairs
    ),

    pairs_tasks(
        SortedPairs,
        Tasks
    ),

    assign_tasks(
        Tasks,
        Assigned
    ),

    findall(
        Json,
        (
            member(
                T,
                Tasks
            ),

            result_for_task(
                T,
                Assigned,
                Json
            )
        ),
        Decisions
    ),

    Result =
        _{
            decisions: Decisions
        }.


pairs_tasks(
    [],
    []
).

pairs_tasks(
    [_Key-T | Rest],
    [T | Tasks]
) :-
    pairs_tasks(
        Rest,
        Tasks
    ).