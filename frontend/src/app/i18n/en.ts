// All interface text in English. Screens never contain text directly:
// they use a key, e.g. {{ 'nav.findHelp' | t }}.
// To add Hindi later, copy this file to hi.ts, translate the values and
// register it in translation.service.ts. Words in {braces} are filled in at runtime.

export const EN: Record<string, string> = {
  // App name and navigation
  'app.name': 'Sahyog',
  'app.tagline': 'Share what you have. Find what you need.',
  'nav.home': 'Home',
  'nav.findHelp': 'Find Help',
  'nav.giveHelp': 'Give Help',
  'nav.myRequests': 'My Requests',
  'nav.profile': 'Profile',
  'nav.admin': 'Admin',
  'nav.login': 'Log in',
  'nav.register': 'Join Sahyog',
  'nav.logout': 'Log out',
  'nav.menu': 'Menu',

  // Common words and buttons
  'common.loading': 'Loading...',
  'common.save': 'Save',
  'common.cancel': 'Cancel',
  'common.back': 'Back',
  'common.close': 'Close',
  'common.yes': 'Yes',
  'common.no': 'No',
  'common.tryAgain': 'Try again',
  'common.loadMore': 'Show more',
  'common.optional': 'optional',
  'common.verified': 'Verified',
  'common.organisation': 'Organisation',

  // Home page
  'home.title': 'Help reaches faster when neighbours share',
  'home.subtitle':
    'Give food, medicines, clothes and other essentials you do not need. Find what your family needs, close to home.',
  'home.findTitle': 'I need something',
  'home.findText': 'Search items people near you are giving away.',
  'home.giveTitle': 'I want to give',
  'home.giveText': 'List items you can share. You decide who receives them.',
  'home.howTitle': 'How it works',
  'home.step1': 'A giver lists an item.',
  'home.step2': 'You ask for it and the giver approves.',
  'home.step3': 'You meet, the giver hands it over.',
  'home.step4': 'You confirm you received it. Done!',
  'home.welcome': 'Welcome, {name}',

  // Not found page
  'notFound.title': 'Page not found',
  'notFound.text': 'This page does not exist. It may have been moved.',
  'notFound.home': 'Go to the home page',

  // Error messages shown when the API gives no message
  'error.network': 'Cannot reach Sahyog right now. Please check your internet and try again.',
  'error.generic': 'Something went wrong. Please try again.',
  'error.sessionEnded': 'Please log in again.',
  'error.notAllowed': 'You are not allowed to do this.',

  // Request statuses (badges)
  'status.Pending': 'Waiting for reply',
  'status.Approved': 'Approved',
  'status.Rejected': 'Not approved',
  'status.Cancelled': 'Cancelled',
  'status.Expired': 'Expired',
  'status.HandedOver': 'Handed over',
  'status.Completed': 'Completed',
  'status.Disputed': 'Problem reported',
  'status.Unconfirmed': 'Not confirmed',
  'status.ClosedNotReceived': 'Closed - not received',
};
