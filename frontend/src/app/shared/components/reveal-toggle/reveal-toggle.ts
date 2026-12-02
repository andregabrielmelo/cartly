import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideEye, lucideEyeOff } from '@ng-icons/lucide';
import { HlmInputGroupButton } from '@spartan-ng/helm/input-group';
import { HlmTooltip } from '@spartan-ng/helm/tooltip';

/**
 * The eye button that shows or hides a hidden value as it's typed: a password, an API key, a
 * code. It goes in the field's `hlm-input-group-addon`; the page binds `revealed` and sets the
 * input's `type` from it (`'text'` or `'password'`).
 */
@Component({
  selector: 'app-reveal-toggle',
  imports: [NgIcon, HlmInputGroupButton, HlmTooltip],
  providers: [provideIcons({ lucideEye, lucideEyeOff })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reveal-toggle.html',
})
export class RevealToggle {
  /** Whether the value is shown. */
  readonly revealed = model(false);
  /** The id of the input it controls. */
  readonly controls = input.required<string>();
  /** What's hidden, for the button's label: "Show password", "Hide API key". */
  readonly subject = input('password');

  protected readonly label = computed(
    () => `${this.revealed() ? 'Hide' : 'Show'} ${this.subject()}`,
  );
}
