import { roleGuard } from './core/guards/auth.guard';
import { routes } from './app.routes';

describe('application routes', () => {
  it('restricts the new-ticket page to employees', () => {
    const layoutRoute = routes.find((route) => route.path === '' && route.children);
    const createTicketRoute = layoutRoute?.children?.find((route) => route.path === 'tickets/new');

    expect(createTicketRoute?.loadComponent).toBeDefined();
    expect(createTicketRoute?.canActivate).toContain(roleGuard);
    expect(createTicketRoute?.data?.['roles']).toEqual(['Employee']);
  });

  it('restricts the reporting-head reviews page to reporting heads only', () => {
    const layoutRoute = routes.find((route) => route.path === '' && route.children);
    const reportingHeadRoute = layoutRoute?.children?.find((route) => route.path === 'reporting-head');

    expect(reportingHeadRoute?.loadComponent).toBeDefined();
    expect(reportingHeadRoute?.canActivate).toContain(roleGuard);
    expect(reportingHeadRoute?.data?.['roles']).toEqual(['ReportingHead']);
  });
});
