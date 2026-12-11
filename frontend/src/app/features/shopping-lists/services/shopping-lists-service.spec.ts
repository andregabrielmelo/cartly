import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ShoppingListsService } from './shopping-lists-service';
import { aList } from '../testing/shopping-lists-testing';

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

  it('lists a page with the API query parameter names', () => {
    const { service, httpMock } = setup();

    service.list({ page: 1, perPage: 50, sort: 'store', q: 'feira' }).subscribe();
    const request = httpMock.expectOne('api/shopping-lists?page=1&per_page=50&sort=store&q=feira');
    request.flush({ items: [], page: 1, perPage: 50, totalCount: 0, totalPages: 0 });

    expect(request.request.method).toBe('GET');
    httpMock.verify();
  });

  it('reads a list with its owner and members expanded', () => {
    const { service, httpMock } = setup();

    service.get('list-1').subscribe();
    const request = httpMock.expectOne('api/shopping-lists/list-1?expand=owner,members');
    request.flush(aList());

    expect(request.request.method).toBe('GET');
    httpMock.verify();
  });

  it('sends the version it saw as If-Match on list changes', () => {
    const { service, httpMock } = setup();

    service.update('list-1', { name: 'Party' }, 7).subscribe();
    const request = httpMock.expectOne('api/shopping-lists/list-1');
    request.flush(aList());

    expect(request.request.method).toBe('PATCH');
    expect(request.request.headers.get('If-Match')).toBe('"7"');
    httpMock.verify();
  });

  it('checks and unchecks items with absolute operations', () => {
    const { service, httpMock } = setup();

    service.setChecked('list-1', 'item-1', true).subscribe();
    service.setChecked('list-1', 'item-1', false).subscribe();

    const [check, uncheck] = httpMock.match('api/shopping-lists/list-1/items/item-1');
    check.flush(aList());
    uncheck.flush(aList());

    expect(check.request.method).toBe('PATCH');
    expect(check.request.body).toEqual({ checked: true });
    expect(uncheck.request.body).toEqual({ checked: false });
    httpMock.verify();
  });

  it('leaves a list by deleting your own membership', () => {
    const { service, httpMock } = setup();

    service.leave('list-1').subscribe();
    const request = httpMock.expectOne('api/shopping-lists/list-1/members/me');
    request.flush(null);

    expect(request.request.method).toBe('DELETE');
    httpMock.verify();
  });
});
