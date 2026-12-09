// TypeScript shapes of the JSON the API sends and receives.
// They mirror the C# DTO classes in backend/Sahyog.Api/Features/*/…Dtos.cs.

export type AccountType = 'Individual' | 'Organisation';
export type OrganisationStatus = 'NotApplicable' | 'Pending' | 'Verified' | 'Rejected';

export type RequestStatus =
  | 'Pending'
  | 'Approved'
  | 'Rejected'
  | 'Cancelled'
  | 'Expired'
  | 'HandedOver'
  | 'Completed'
  | 'Disputed'
  | 'Unconfirmed'
  | 'ClosedNotReceived';

export type ViewerRole = 'Requester' | 'Provider' | 'Admin';

/** Buttons the API says the current user may press on a request. */
export type RequestAction =
  | 'approve'
  | 'reject'
  | 'handed-over'
  | 'cancel'
  | 'received'
  | 'not-received'
  | 'admin-cancel'
  | 'admin-resolve';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  hasMore: boolean;
}

// ----- Reference data (dropdowns) -----

export interface State {
  id: number;
  name: string;
}

export interface District {
  id: number;
  name: string;
}

export interface Category {
  id: number;
  name: string;
  /** A Bootstrap Icons name, e.g. "basket". */
  icon: string;
}

// ----- Accounts -----

export interface Profile {
  id: string;
  fullName: string;
  displayName: string;
  phone: string;
  email: string | null;
  accountType: AccountType;
  organisationName: string | null;
  organisationStatus: OrganisationStatus;
  organisationReviewNote: string | null;
  stateId: number;
  stateName: string;
  districtId: number;
  districtName: string;
  area: string;
  pinCode: string;
  addressLine: string | null;
  showFullAddress: boolean;
  isAdmin: boolean;
  canParticipate: boolean;
  createdAt: string;
}

export interface AuthResponse {
  token: string;
  expiresAt: string;
  user: Profile;
}

export interface ProfileFields {
  fullName: string;
  email: string | null;
  organisationName: string | null;
  stateId: number;
  districtId: number;
  area: string;
  pinCode: string;
  addressLine: string | null;
  showFullAddress: boolean;
}

export interface RegisterBody extends ProfileFields {
  phone: string;
  password: string;
  accountType: AccountType;
}

// ----- Listings -----

export interface Provider {
  displayName: string;
  isOrganisation: boolean;
  isVerified: boolean;
  phone: string | null;
  addressLine: string | null;
}

export interface Resource {
  id: number;
  title: string;
  description: string;
  categoryId: number;
  categoryName: string;
  categoryIcon: string;
  quantityAvailable: number;
  unit: string;
  stateId: number;
  stateName: string;
  districtId: number;
  districtName: string;
  area: string;
  pinCode: string;
  isActive: boolean;
  deactivationNote: string | null;
  createdAt: string;
  updatedAt: string;
  provider: Provider;
  isMine: boolean;
  contactHidden: boolean;
  pendingRequestCount: number | null;
  myOpenRequestId: number | null;
  /** Changes every time the listing is saved; sent back when editing (see SaveResourceBody). */
  version: string;
}

export interface SaveResourceBody {
  categoryId: number;
  title: string;
  description: string | null;
  quantity: number;
  unit: string;
  stateId: number;
  districtId: number;
  area: string;
  pinCode: string;
  addressLine: string | null;
  /** Only when editing: the version the form was filled from. The API refuses the save if it changed. */
  version?: string | null;
}

export interface ResourceSearch {
  search?: string;
  categoryId?: number | null;
  stateId?: number | null;
  districtId?: number | null;
  pinCode?: string;
  page?: number;
  pageSize?: number;
}

// ----- Requests -----

export interface Person {
  displayName: string;
  isOrganisation: boolean;
  isVerified: boolean;
  districtName: string;
  area: string;
  phone: string | null;
  addressLine: string | null;
}

export interface HistoryEntry {
  fromStatus: RequestStatus | null;
  toStatus: RequestStatus;
  changedBy: string;
  note: string | null;
  changedAt: string;
}

export interface ResourceRequest {
  id: number;
  status: RequestStatus;
  quantity: number;
  message: string | null;
  createdAt: string;
  updatedAt: string;
  handedOverAt: string | null;
  resource: {
    id: number;
    title: string;
    unit: string;
    categoryName: string;
    categoryIcon: string;
    isActive: boolean;
  };
  provider: Person;
  requester: Person;
  viewerRole: ViewerRole;
  allowedActions: RequestAction[];
  history: HistoryEntry[] | null;
}

export type RequestListFilter = 'Open' | 'Closed' | 'All';

// ----- Admin -----

export interface AdminSummary {
  organisationsWaiting: number;
  requestsNeedingReview: number;
  openRequests: number;
  activeListings: number;
  members: number;
  completedRequests: number;
}

export interface AdminUser {
  id: string;
  fullName: string;
  displayName: string;
  phone: string;
  email: string | null;
  accountType: AccountType;
  organisationName: string | null;
  organisationStatus: OrganisationStatus;
  organisationReviewNote: string | null;
  stateName: string;
  districtName: string;
  area: string;
  pinCode: string;
  addressLine: string | null;
  isAdmin: boolean;
  isBlocked: boolean;
  blockedReason: string | null;
  createdAt: string;
}

// ----- Sahyog Sehat -----

export type SehatCategory = 'HomemadeRecipes' | 'HealthFactsAndNews' | 'InspiringStories' | 'WellnessTips';

export interface SehatArticle {
  id: number;
  category: SehatCategory;
  title: string;
  /** Plain text; line breaks are kept when shown. */
  content: string;
  /** Null while the article is a draft. */
  publishedAt: string | null;
  updatedAt: string;
  isFeatured: boolean;
}

/** What the admin editor loads: the article everyone sees now and the unpublished draft. */
export interface SehatAdminView {
  featured: SehatArticle | null;
  draft: SehatArticle | null;
}

export interface SaveSehatArticleBody {
  category: SehatCategory;
  title: string;
  content: string;
}
