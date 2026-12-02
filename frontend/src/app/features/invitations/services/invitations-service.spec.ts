import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { InvitationsService } from './invitations-service';

describe('InvitationsService', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    return {
      service: TestBed.inject(InvitationsService),
      httpMock: TestBed.inject(HttpTestingController),
    };
  }

  it('previews an invitation with the token in a POST body, never in the URL', () => {
    const { service, httpMock } = setup();

    service.preview('secret-token').subscribe();
    const request = httpMock.expectOne('api/invitations/preview');
    request.flush({ listId: 'list-1', listName: 'Groceries', invitedBy: 'Ada', forEmail: false });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ token: 'secret-token' });
    httpMock.verify();
  });

  it('accepts an invitation with the token in a POST body, never in the URL', () => {
    const { service, httpMock } = setup();

    service.accept('list-1', 'secret-token').subscribe();
    const request = httpMock.expectOne('api/shopping-lists/list-1/members');
    request.flush({ listId: 'list-1', userId: 2, role: 'Member' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ invitationToken: 'secret-token' });
    httpMock.verify();
  });
});
