/*
 * Общая свободная ёмкость сотрудника за весь план.
 *
 * Оставлена для общей оценки сотрудника.
 * Для проверки конкретной задачи используется
 * deadline_remaining/3.
 */
remaining_capacity(E, Remaining) :-
    employee_capacity(E, Capacity),
    employee_used(E, Used),
    Remaining is max(0, Capacity - Used).


/*
 * Свободная ёмкость задачи с учётом только
 * уже существующей работы, пересекающей её интервал.
 */
existing_deadline_remaining(T, E, Remaining) :-
    task_capacity(T, E, Capacity),
    task_existing_used(T, E, Used),
    Remaining is Capacity - Used.


/*
 * Часы ранее выбранных Prolog-задач,
 * которые пересекаются с текущей задачей.
 *
 * Если интервалы не пересекаются, предыдущая задача
 * не расходует ёмкость текущего интервала.
 */
selected_used(T, E, Used) :-
    task(T, From, To, _, _),

    findall(
        Hours,
        (
            selected_employee(Other, E),
            Other \= T,

            task(
                Other,
                OtherFrom,
                OtherTo,
                Hours,
                _
            ),

            intervals_overlap(
                From,
                To,
                OtherFrom,
                OtherTo
            )
        ),
        HoursList
    ),

    sum_list(
        HoursList,
        Used
    ).


/*
 * Свободная ёмкость текущей задачи
 * с учётом:
 *
 * 1. существующей работы внутри интервала;
 * 2. ранее выбранных Prolog-задач,
 *    пересекающихся с интервалом.
 */
selected_deadline_remaining(T, E, Remaining) :-
    task_capacity(
        T,
        E,
        Capacity
    ),

    task_existing_used(
        T,
        E,
        ExistingUsed
    ),

    selected_used(
        T,
        E,
        SelectedUsed
    ),

    Remaining is
        Capacity -
        ExistingUsed -
        SelectedUsed.


/*
 * Основной остаток ёмкости для задачи.
 */
deadline_remaining(T, E, Remaining) :-
    selected_deadline_remaining(
        T,
        E,
        Remaining
    ).


/*
 * Задача помещается в интервал сотрудника.
 */
fits(T, E, Hours) :-
    deadline_remaining(
        T,
        E,
        Remaining
    ),

    Remaining >= Hours.


/*
 * Пересечение двух календарных интервалов.
 *
 * Границы включительные.
 */
intervals_overlap(
    From1,
    To1,
    From2,
    To2
) :-
    From1 =< To2,
    From2 =< To1.