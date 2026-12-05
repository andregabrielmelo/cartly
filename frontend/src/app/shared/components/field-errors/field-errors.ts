import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import type { FieldTree } from '@angular/forms/signals';

/**
 * Every error of one Signal Forms field (ADR 026): its validators' messages and the API's,
 * shown once the field has been touched (on blur, or by submitting). Its list's id is
 * `{for}-errors`, which the field's input names in `aria-describedby`.
 */
@Component({
  selector: 'app-field-errors',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './field-errors.html',
})
export class FieldErrors<T> {
  readonly field = input.required<FieldTree<T>>();
  /** The id of the input the errors are about. */
  readonly for = input.required<string>();

  protected readonly state = computed(() => this.field()());
  protected readonly shown = computed(() => this.state().touched() && this.state().invalid());
}
