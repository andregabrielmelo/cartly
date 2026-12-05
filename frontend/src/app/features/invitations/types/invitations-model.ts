import type { ApiSchema } from '../../../core/types/api-schema';

// Shapes returned when opening an invitation, generated from the API's OpenAPI document.
export type InvitationPreview = ApiSchema<'InvitationPreviewResponse'>;
export type AcceptedInvitation = ApiSchema<'AddMemberResponse'>;
