import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Resource } from '../core/models';
import { TranslatePipe } from '../i18n/translation.service';
import { TimeAgoPipe } from './time-ago.pipe';

/** One listing in the Find Help results: what, how many, where, who. The whole card is a link. */
@Component({
  selector: 'app-resource-card',
  imports: [RouterLink, TranslatePipe, TimeAgoPipe],
  template: `
    @let r = resource();
    <a [routerLink]="['/find', r.id]" class="card card-link-hover h-100 text-decoration-none text-body">
      <div class="card-body d-flex gap-3">
        <span class="icon-circle" [attr.title]="r.categoryName"><i class="bi" [class]="'bi-' + r.categoryIcon"></i></span>
        <div class="flex-grow-1 min-w-0">
          <div class="small text-secondary">{{ r.categoryName }}</div>
          <h3 class="h6 fw-bold mb-1 text-truncate">{{ r.title }}</h3>
          <div class="fw-semibold text-primary mb-1">
            {{ 'find.available' | t: { quantity: r.quantityAvailable, unit: r.unit } }}
          </div>
          <div class="small text-secondary">
            <i class="bi bi-geo-alt"></i> {{ r.area }}, {{ r.districtName }} · {{ r.pinCode }}
          </div>
          <div class="small text-secondary mt-1 d-flex flex-wrap align-items-center gap-1">
            <span><i class="bi" [class]="r.provider.isOrganisation ? 'bi-building' : 'bi-person'"></i> {{ r.provider.displayName }}</span>
            @if (r.provider.isVerified) {
              <span class="badge text-bg-success"><i class="bi bi-patch-check-fill"></i> {{ 'common.verified' | t }}</span>
            }
            <span>· {{ r.createdAt | timeAgo }}</span>
          </div>
        </div>
      </div>
    </a>
  `,
  styles: `
    .min-w-0 {
      min-width: 0;
    }
  `,
})
export class ResourceCard {
  readonly resource = input.required<Resource>();
}
