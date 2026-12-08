import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards';
import { Login } from './features/auth/login';
import { Profile } from './features/auth/profile';
import { Register } from './features/auth/register';
import { FindHelp } from './features/find-help/find-help';
import { ResourceDetails } from './features/find-help/resource-details';
import { IncomingRequests } from './features/give-help/incoming-requests';
import { ListingForm } from './features/give-help/listing-form';
import { MyListings } from './features/give-help/my-listings';
import { Home } from './features/home/home';
import { MyRequests } from './features/my-requests/my-requests';
import { RequestDetails } from './features/my-requests/request-details';
import { NotFound } from './features/not-found/not-found';

// Every page of the app and its address. Guards (core/guards.ts) protect member/admin pages.
export const routes: Routes = [
  { path: '', component: Home, title: 'Sahyog' },
  { path: 'find', component: FindHelp, title: 'Find Help - Sahyog' },
  { path: 'find/:id', component: ResourceDetails, title: 'Item - Sahyog' },
  { path: 'give', component: MyListings, canActivate: [authGuard], title: 'Give Help - Sahyog' },
  { path: 'give/new', component: ListingForm, canActivate: [authGuard], title: 'List an item - Sahyog' },
  { path: 'give/requests', component: IncomingRequests, canActivate: [authGuard], title: 'Requests for my items - Sahyog' },
  { path: 'give/:id/edit', component: ListingForm, canActivate: [authGuard], title: 'Edit listing - Sahyog' },
  { path: 'requests', component: MyRequests, canActivate: [authGuard], title: 'My Requests - Sahyog' },
  { path: 'requests/:id', component: RequestDetails, canActivate: [authGuard], title: 'My request - Sahyog' },
  { path: 'login', component: Login, canActivate: [guestGuard], title: 'Log in - Sahyog' },
  { path: 'register', component: Register, canActivate: [guestGuard], title: 'Join Sahyog' },
  { path: 'profile', component: Profile, canActivate: [authGuard], title: 'My profile - Sahyog' },
  { path: '**', component: NotFound, title: 'Page not found - Sahyog' },
];
