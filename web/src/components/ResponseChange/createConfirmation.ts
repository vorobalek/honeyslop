import { ConfirmationRequest } from '../../lib/confirmation';
import { ResponseChangeModeType } from '../../types/responseChangeModeType';

export function createConfirmation(mode: ResponseChangeModeType, forStatic: boolean): ConfirmationRequest {
    return mode === 'regenerate'
        ? {
              question: 'Create this entry?',
              detail: forStatic
                  ? 'The model writes a response for static files. No request gets it until it is saved as the answer to them.'
                  : 'The model writes a response for this request.',
              button: 'Create',
          }
        : {
              question: 'Create this entry with your response?',
              detail: forStatic
                  ? 'No request gets it until it is saved as the answer to static files.'
                  : 'Your response is served for this request from now on.',
              button: 'Create',
          };
}
