---
title: "ADR 026: Signal Forms, with every error of a field shown"
weight: 260
---

# ADR 026: Signal Forms, with every error of a field shown

## Status
Accepted.

## Context

Every form was a reactive form (`FormBuilder`, `formControlName`), and errors showed one at a time.
- **The account pages** wrote one combined message per field (`@if (touched && invalid)`, "Enter a name of 2 to 100 characters"), whichever rule had failed.
- **The dialogs** used Spartan's `hlm-field-error`, one element per validator.
- **The API's 400 field errors** (ADR 009) are a list of messages per field, such as every password rule Identity refused. Only the first was shown, and in different places: a page message, or a signal per field.

Angular 22 made Signal Forms (`@angular/forms/signals`) stable:
- the model is a signal;
- each validator carries its message;
- a field's `errors()` lists every error;
- `submit(form, action)` attaches the errors its action returns to their fields.

## Decision

- **Every form is a Signal Form:**
  - a `signal` model;
  - `form(model, schema)` with validators that each carry a message;
  - `[formField]` on each control, which also binds Spartan's `hlm-select` through its `ControlValueAccessor`, and drives Spartan's invalid styling (`aria-invalid`).
- **A field shows all of its errors:**
  - `FieldErrors` (`shared/forms`, `<app-field-errors [field] for>`) lists every message once the field is touched;
  - the control names the list in `aria-describedby`.
- **The API's field errors land on their fields:**
  - `fieldErrorsFrom(error, { apiField: form.x })` turns a 400's `errors` map into Signal Forms errors, which the `submit()` action returns;
  - Signal Forms clears them once the field's value changes;
  - a failure that isn't about a field stays the page's or dialog's own message.
- **No new reactive forms.**

## Alternatives

- **Keep reactive forms and list every validator error.** It's smaller, but the messages would stay in the templates, one block per rule, and the API's errors would still need their own signals per field.
- **Show only the first error**, as Angular's guide does. A field that fails two rules, such as a password Identity refuses for two reasons, would hide the second until the first is fixed.

## Consequences

- One way of showing errors in every form, and messages live next to the rules that make them.
- `submit()` runs its action asynchronously, so specs that flush a request wait for the rest of the action (`shared/testing/settle.ts`) before expecting the next request.
- `FormField` adds `required`, `maxlength`, `min` and `max` attributes from the validators, so a field can't be typed past its maximum. Forms are `novalidate`, so the browser's own messages never show.
