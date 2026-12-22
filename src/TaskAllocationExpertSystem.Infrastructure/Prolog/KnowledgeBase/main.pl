:- use_module(library(http/json)).
:- use_module(library(lists)).

:- consult([
    employees,
    skills,
    tasks,
    availability,
    scoring,
    explanations,
    assignment_rules
]).

:- initialization(main, main).


main :-
    catch(
        run,
        Error,
        (
            print_message(error, Error),
            halt(1)
        )
    ).


run :-
    current_prolog_flag(argv, Arguments),

    Arguments = [Facts | _],

    consult(Facts),

    solve(Result),

    json_write_dict(
        current_output,
        Result
    ),

    nl.