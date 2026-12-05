import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ProfileService } from './profile-service';

describe('ProfileService', () => {
  it('saves the profile as a PUT of the user', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const service = TestBed.inject(ProfileService);
    const httpMock = TestBed.inject(HttpTestingController);

    service.update(7, { name: 'Grace Hopper' }).subscribe();
    const request = httpMock.expectOne('api/users/7');
    request.flush({ user: { id: 7, name: 'Grace Hopper' } });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ name: 'Grace Hopper' });
    httpMock.verify();
  });
});
