:- dynamic employee/2.
:- dynamic employee_capacity/2.
:- dynamic employee_used/2.
:- dynamic employee_skill/3.

active(E) :-
    employee(E, 1).