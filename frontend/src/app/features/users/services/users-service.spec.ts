import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { UsersService } from './users-service';
import type { UserPage } from '../types/users-model';

describe('UsersService', () => {
  function setup() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    return {
      service: TestBed.inject(UsersService),
      httpMock: TestBed.inject(HttpTestingController),
    };
  }

  it('requests a page of users with the API query parameter names', () => {
    const { service, httpMock } = setup();
    let received: UserPage | undefined;

    service.list({ page: 2, perPage: 20 }).subscribe((page) => (received = page));
    const request = httpMock.expectOne('api/users?page=2&per_page=20');
    request.flush({ items: [], page: 2, perPage: 20, totalCount: 0, totalPages: 0 });

    expect(request.request.method).toBe('GET');
    expect(received?.page).toBe(2);
    httpMock.verify();
  });

  it('sends the sort and the search when there are some', () => {
    const { service, httpMock } = setup();

    service.list({ page: 1, perPage: 10, sort: '-name', q: 'ada' }).subscribe();

    httpMock.expectOne('api/users?page=1&per_page=10&sort=-name&q=ada').flush({
      items: [],
      page: 1,
      perPage: 10,
      totalCount: 0,
      totalPages: 0,
    });
    httpMock.verify();
  });

  it('deletes a user by id', () => {
    const { service, httpMock } = setup();

    service.delete(7).subscribe();
    const request = httpMock.expectOne('api/users/7');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    httpMock.verify();
  });
});
