import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ShoppingListsService } from './shopping-lists-service';
import { aList } from './testing';

describe('ShoppingListsService', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    return {
      service: TestBed.inject(ShoppingListsService),
      httpMock: TestBed.inject(HttpTestingController),
    };
  }

  it('lists a status with the API query parameter names', () => {
    const { service, httpMock } = setup();

    service.list('Completed', 1, 50).subscribe();
    const request = httpMock.expectOne(
      'api/lists?status=Completed&ownership=all&page=1&per_page=50',
    );
    request.flush({ items: [], page: 1, perPage: 50, totalCount: 0, totalPages: 0 });

    expect(request.request.method).toBe('GET');
    httpMock.verify();
  });

  it('sends the version it saw as If-Match on list changes', () => {
    const { service, httpMock } = setup();

    service.update('list-1', { name: 'Party' }, 7).subscribe();
    const request = httpMock.expectOne('api/lists/list-1');
    request.flush(aList());

    expect(request.request.method).toBe('PATCH');
    expect(request.request.headers.get('If-Match')).toBe('"7"');
    httpMock.verify();
  });

  it('completes a trip against a version', () => {
    const { service, httpMock } = setup();

    service.complete('list-1', { shoppedOn: '2026-11-17', carryOver: true }, 9).subscribe();
    const request = httpMock.expectOne('api/lists/list-1/complete');
    request.flush({ list: aList(), carryOverListId: null });

    expect(request.request.body).toEqual({ shoppedOn: '2026-11-17', carryOver: true });
    expect(request.request.headers.get('If-Match')).toBe('"9"');
    httpMock.verify();
  });

  it('checks and unchecks items with absolute operations', () => {
    const { service, httpMock } = setup();

    service.setChecked('list-1', 'item-1', true).subscribe();
    service.setChecked('list-1', 'item-1', false).subscribe();

    httpMock.expectOne('api/lists/list-1/items/item-1/check').flush(aList());
    httpMock.expectOne('api/lists/list-1/items/item-1/uncheck').flush(aList());
    httpMock.verify();
  });

  it('moves an item after another, or to the top with null', () => {
    const { service, httpMock } = setup();

    service.move('list-1', 'item-2', null).subscribe();
    const request = httpMock.expectOne('api/lists/list-1/items/item-2/position');
    request.flush(aList());

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ afterItemId: null });
    httpMock.verify();
  });

  it('sends invitation tokens in a POST body, never in the URL', () => {
    const { service, httpMock } = setup();

    service.acceptInvitation('secret-token').subscribe();
    const request = httpMock.expectOne('api/invitations/accept');
    request.flush({ listId: 'list-1' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ token: 'secret-token' });
    httpMock.verify();
  });
});
