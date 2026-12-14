import { roleGuard } from './core/guards/auth.guard';
import { CreateTicketComponent } from './features/tickets/create-ticket/create-ticket.component';
import { MainLayoutComponent } from './shared/layout/main-layout/main-layout.component';
import { routes } from './app.routes';

describe('application routes', () => {
  it('restricts the new-ticket page to employees', () => {
    const layoutRoute = routes.find((route) => route.component === MainLayoutComponent);
    const createTicketRoute = layoutRoute?.children?.find((route) => route.path === 'tickets/new');

    expect(createTicketRoute?.component).toBe(CreateTicketComponent);
    expect(createTicketRoute?.canActivate).toContain(roleGuard);
    expect(createTicketRoute?.data?.['roles']).toEqual(['Employee']);
  });
});
