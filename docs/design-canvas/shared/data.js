/* GameKnights design canvas: the one data file.
   Written by hand from EXAMPLE-DATA.md, the only source of example facts. Every board reads its facts
   from here. A fact a board needs that is not here is added to EXAMPLE-DATA.md first, then here. */
window.GKD = (function () {
  const club = {
    name: 'South Side Board Games',
    mark: 'SS',
    where: 'Glasgow (the south side)',
    link: '[club site]/n/7Kq2mR',
    linkPath: '/n/7Kq2mR',
    usual: 'Every Monday, 18:30–22:30',
    venue: '[Venue name]',
    venueFull: '[Venue name], [address], Glasgow',
    venueLine: '18:30–22:30 · [Venue name], Glasgow',
    secondVenue: '[Second venue name]',
    oneOffLine: 'One-off · 18:30–22:30 · [Second venue name], Glasgow',
    welcome: 'A free board games night every Monday, 18:30–22:30, on Glasgow\'s south side. Everyone welcome, new or experienced.',
    findUs: ['WhatsApp group (by request)', 'Facebook group', 'BGG guild', 'hello@southsideboardgames.example'],
    email: 'hello@southsideboardgames.example',
    points: { p1: 3, p2: 2, p3: 1, ok: 0.5 },
    pointsLine: '1st 3 · 2nd 2 · 3rd 1 · OK 0.5',
    selection: 'Democracy: everyone ranks their top 3; hosts offer games',
    tableLimit: 14,
    /* Club settings defaults, which Series and New night inherit (the 28 Dec night uses them). */
    tableBuildingDefault: 'Democracy · Points (Borda)',
    selectionDefault: 'Democracy',
    methodDefault: 'Points (Borda)',
    newForNights: 3,
    newForLine: 'New for the first 3 nights',
    version: 'v1.4.0'
  };

  /* People and roles. Robin is an organiser and a system admin; Martin is a system admin and an organiser. */
  const people = {
    sam: { name: 'Sam', full: 'Sam Pike', role: 'member', account: true, signIn: 'Google · sam@example.org', notifyEmail: 'sam.games@example.net', emailOn: true, bgg: null /* BGG username not set, everywhere */ },
    robin: { name: 'Robin', role: 'organiser', organiser: true, admin: true, account: true, bgg: '[Robin\'s BGG username]' },
    martin: { name: 'Martin', role: 'admin', organiser: true, admin: true, account: true },
    ellis: { name: 'Ellis', role: 'member', account: true },
    zach: { name: 'Zach', role: 'member', account: true }, ben: { name: 'Ben', role: 'member', account: true }, olivia: { name: 'Olivia', role: 'member', account: true },
    hannah: { name: 'Hannah', full: 'Hannah Hughes', role: 'member', account: true },
    jo: { name: 'Jo', role: 'notMember', account: true },
    visitor: { name: null, role: 'visitor', account: false },
    visitorNamed: { name: 'Kim', role: 'visitor', account: false }
  };
  /* Who sees what (Navigation): the role decides the header, tabs and Me menu. */
  const roles = {
    member: { header: ['Nights', 'Past nights', 'Collection', 'Stats'], tabs: ['Nights', 'Me'], me: ['My account', 'Past nights', 'Collection', 'Stats', 'Sign out'] },
    organiser: { header: ['Nights', 'Past nights', 'Collection', 'Stats', 'Organise'], tabs: ['Nights', 'Organise', 'Me'], me: ['My account', 'Past nights', 'Collection', 'Stats', 'Sign out'] },
    admin: { header: ['Nights', 'Past nights', 'Collection', 'Stats', 'Organise', 'Admin'], tabs: ['Nights', 'Organise', 'Me'], me: ['My account', 'Past nights', 'Collection', 'Stats', 'Admin', 'Sign out'] },
    /* A member with no account came by the club link: they see Collection; Past nights and Stats are for members with an account.
       With no name yet the Me menu is Collection and Sign in; with a name given it is the name, Notifications
       (the name-only page), Collection, "Forget me on this device" and Sign in. */
    visitor: { header: ['Nights', 'Collection'], tabs: ['Nights', 'Me'], me: ['Collection', 'Sign in'], signIn: true },
    visitorNamed: { header: ['Nights', 'Collection'], tabs: ['Nights', 'Me'], me: ['{name}', 'Notifications', 'Collection', 'Forget me on this device', 'Sign in'], signIn: true },
    /* Signed in, and has never used the club link: not a member. */
    notMember: { header: ['Nights', 'Past nights'], tabs: ['Nights', 'Me'], me: ['My account', 'Past nights', 'Sign out'] },
    signedOut: { header: [], tabs: [], me: [], signIn: true }
  };
  const organiseMenu = ['Organise', 'Night control', 'Series', 'Build tables', 'Members', 'Policies', 'Club settings', 'Audit trail'];
  const adminMenu = ['Theme', 'Email', 'Import', 'Export', 'Backups', 'System admins'];

  const counts = {
    members: 58, newMembers: 4, membersLine: '58 members · 4 new',
    accounts: 46, nameOnly: 12, systemAdmins: 2,
    nameOnlyMatches: 2,
    /* publishedTables is the sum of the Past nights list's tables: 177 in 2026 + 12 in 2025. */
    importFile: { people: 48, pastNights: 27, gamesOffered: 326, publishedTables: 189 },
    export: { people: 58, accounts: 46, nameOnly: 12, nights: 28, series: 3, gamesOffered: 367 },
    collectionGames: 2730, collectionFiltered: '31 of 2,730 games',
    auditEntries: 21,
    pastNights: 27
  };

  const nameOnly = ['Sam', 'Robin', 'Kim', 'Gus Reid', 'Ivy Shaw', 'Kai Turner', 'Mia Owens', 'Owen Baker', 'Ruby Carter', 'Sue Norris', 'Zoe Palmer', 'Tom Lawson'];
  const nameOnlyMatching = ['Sam', 'Robin'];
  /* The name-only example person (Notifications for someone with a name and no account). */
  const nameOnlyExample = 'Kim';
  /* Approved help notes, drawn with the shell's one Help card in every frame of their board. */
  const help = {
    clubSettings: "Every new game night starts from these. A series can have its own venue, start and end times and policies, and a single night can change any of them. Changing a default here doesn't touch nights already set up.",
    newNight: "A single night that isn't part of a series. It shows up on the club link like any other night.",
    series: "A series sets up nights that repeat. Its nights run on the club's schedule. Skip a date and that night is never created.",
    aiAssistant: "An AI assistant can do what you can do here, for you: sign up for a night, offer games, pick games. It acts as you, and only as you.",
    collection: "Built by syncing members' BGG collections; games not on BGG come from hosts, labelled \"Not on BGG\", with no BGG link. Expansions are not listed as games. A chip with choices shows them. Choose several in one filter to see games with any of them. A game not on BGG has the game types its host set.",
    sheetView: 'This is the club\'s sign-up sheet for this night. Tap "+ Attending this week" and give your name once; this browser remembers you. Then tap your own 1st, 2nd and 3rd Choice to pick from this week\'s games, and "Also happy to play" to tick any others you\'d play. Hosting? Tap "Host games" to add up to 3 games. Everything saves as you go. Can\'t come? Tap your own name. Tables appear in the Tables column once they\'re published.',
    nightPage: "This is the club's page for this night. Tap I'm coming and give your name once; this browser remembers you. Pick your 1st, 2nd and 3rd games, offer to host one if you like, and come back when the tables are published to see where you're sitting. You don't need an account.",
    nights: "Every coming night of the club. Tap I'm coming to sign up, or open a night to pick your games and see who's coming. You don't need an account.",
    homeOut: "This is the start page. If you have the club's link, open it to sign up for game night; no account is needed. If you host or organise, sign in to see your own pages.",
    homeIn: "This is your start page: your next night, and every page you use, one tap away.",
    organise: "Everything an organiser runs: the next night, nights and series, tables, members, policies and the club's settings. Once tables are out, you can open the spare seats so people take one themselves.",
    nightControl: "Every coming night, the step it is on and when each step opens and closes. Change one night's times, open a night, or add a New night.",
    myPicks: "Pick your 1st, 2nd and 3rd games, and mark others OK or Not for me. Choices save as you go. Hover, focus or tap a game's name to see its BGG mechanisms and description.",
    tables: "These are the night's tables. When an organiser opens the spare seats, you can take one here. Your own table is at the top when this browser knows who you are; every table shows its game, its host and the people at it.",
    pastNight: "Read-only. Members with an account see this page. A table's players include its host, once.",
    pastNights: "Members with an account see this page. A cancelled night stays in the list, marked cancelled. Search by a game, a host or a player.",
    myAccount: "Change the name the club sees and, if you like, add your BoardGameGeek and Board Game Arena usernames. Your sign-in is shown as it is and not changed here; choose where the club's emails go, or leave it empty for none. Sign out is in the Me menu.",
    notifications: "Tick Email, Browser or both for each notification and press Save. Browser notifications come only to the phones and computers where you pressed Enable notifications. The reminder times are the club's. You can change this at any time.",
    buildTables: "Build the night's tables here. Use How to build, or tick games in Games by points and seat people yourself: click a name to pick a table, focus a table to seat from Not seated with one click, or drag names on a computer. Checks lists problems with a fix; History keeps every build so you can restore one. Members see nothing until you publish, and nothing blocks publishing.",
    policies: "Policies say who should or shouldn't sit where when tables are built. A hard policy must not be broken; a soft one is a preference, and an earlier soft policy outweighs a later one. Every series and night starts with the club's; pick Series or This night above to change them there.",
    auditTrail: "Every change is kept here, with who did it, how and when. The chips show one kind of change at a time. Some changes, such as a backup or published tables, show only under All.",
    members: "Everyone in the club. Share the club link in the group chat so people can join; reset it only if it leaks, as the old link then stops working. Merge a name-only member into their account when they sign up. A member's name and emails are theirs to change, on their own account. \"Make organiser\" gives someone with an account the organiser's pages. \"New\" marks someone new to the club: everyone is new for their first game nights (the number is on Club settings), and \"Mark new\" or \"Not new\" overrides that; Build tables and the newcomer policy use it.",
    theme: "The theme sets the club's logo, colours and fonts on every page and email. The layout stays the same.",
    email: "The club sends email from its own mail account. Turn it on, then send yourself a test.",
    import: "Import loads your club's history, its past nights, people, games and tables, from one JSON file. Importing only adds what is missing: accounts, roles, the club link, the club's settings and everything already here stay as they are, and importing the same file again adds nothing.",
    export: "Export gives you the whole club's data as one JSON file, in the same shape as the club import file. A night's registrations and tables as CSV or on paper are in Night control.",
    backups: "Backups are copies of all the club's data, kept in the club's storage. They are taken on the schedule below, and you can take one now.",
    systemAdmins: "System admins can use these Admin pages. Pick them from the club's members who have an account. There is always at least one.",
    stats: "Members with an account see this page. Club shows what the club has played, offered and picked; My stats shows your own nights, and only you see it; My collection shows the games you own on BGG, and only you see it. Pick a year or All time. The stats are worked out again shortly after tables are published, a night is imported or cancelled, or people are merged, and \"Updated\" says when. A table's players are its host and the people seated, the host counted once."
  };
  /* Notifications: one row for each message the club sends, in this order, each with Email and Browser, so any
     email can be turned off. Organisers have two more; a name-only member has no role to change. */
  const notifyTypes = ['Offering opens', 'Picking opens', 'Picking closes soon', 'You have a place', 'Tables published', 'No table yet', 'Your seat changed', 'Night moved', 'Night cancelled', 'Your role changed'];
  /* The reminders the club sends before picking closes, up to 3 (Club settings, Schedule): [number, unit]. Notifications has a row for each: "Picking closes soon" for one, numbered from the earliest when there are more. */
  const reminders = [[24, 'hours']];
  /* The help under a row's name. */
  const notifyHelp = { 'You have a place': 'When you\'re on the Reserves List and a place comes free.', 'No table yet': 'When tables are out and you have no table, and when you can choose a spare seat.' };
  const notifyTypesOrganiser = ['Tables not out yet', 'A member claimed a name'];
  const notifyTypesNameOnly = notifyTypes.filter(t => t !== 'Your role changed');

  /* Join name: one set of suggestions everywhere. */
  const join = {
    title: 'Join name',
    typed: 'Sam',
    suggestions: [['Sam Pike', 'last came 14 Dec'], ['Samuel Turner', 'last came 7 Dec']],
    newLine: 'I\'m new: join as “Sam”',
    confirm: 'Join as Sam Pike?',
    welcomeBack: 'Welcome back, Sam. Opening Mon 28 Dec…',
    welcomeNew: 'Welcome, Sam. Opening Mon 28 Dec…',
    list: [['Amber Dawson', '14 Dec'], ['Grace Cole', '7 Dec'], ['Gus Reid', '14 Dec', 'name-only'], ['Hannah Hughes', '14 Dec'], ['Isla Lawson', '7 Dec'], ['Ivy Shaw', '14 Dec', 'name-only'], ['Kai Turner', '14 Dec', 'name-only'], ['Kim', '14 Dec', 'name-only'], ['Lily Fox', '30 Nov'], ['Mia Owens', '14 Dec', 'name-only'], ['Olivia Jennings', '7 Dec'], ['Owen Baker', '14 Dec', 'name-only'], ['Priya Kemp', '30 Nov'], ['Rory Lewis', '14 Dec'], ['Ruby Carter', '14 Dec', 'name-only'], ['Sam Pike', '14 Dec'], ['Samuel Turner', '7 Dec'], ['Sue Norris', '14 Dec', 'name-only'], ['Tom Lawson', '14 Dec', 'name-only'], ['Zach Carter', '16 Nov'], ['Zoe Palmer', '14 Dec', 'name-only']]
  };

  const series = [
    { name: 'Monday meetup', when: 'Every Monday, 18:30–22:30', from: 'Monday 29 June 2026', fromPlain: '29 June 2026', end: 'No end date', venue: '[Venue name], [address], Glasgow', state: 'Active' },
    { name: 'Big game Saturday', state: 'Ended' },
    { name: 'Summer garden games', state: 'Ended' }
  ];
  /* The two December 2025 nights came from the club's sheet: one-off nights, before Monday meetup began. */
  const oneOffs2025 = ['Mon 8 December 2025', 'Mon 15 December 2025'];

  /* Nights, in date order. */
  const nights = [
    { id: '2026-11-23', day: 'Monday', date: '23 November 2026', short: 'Mon 23 Nov', state: 'Cancelled', past: true },
    { id: '2026-11-30', day: 'Monday', date: '30 November 2026', short: 'Mon 30 Nov', past: true, tables: 10, people: 42, games: 33 },
    { id: '2026-12-07', day: 'Monday', date: '7 December 2026', short: 'Mon 7 Dec', past: true, tables: 9, people: 38, games: 29 },
    { id: '2026-12-14', day: 'Monday', date: '14 December 2026', short: 'Mon 14 Dec', past: true, state: 'Tables out', tables: 10, people: 41, games: 31 },
    { id: '2026-12-21', day: 'Monday', date: '21 December 2026', short: 'Mon 21 Dec', state: 'Skipped' },
    { id: '2026-12-28', day: 'Monday', date: '28 December 2026', short: 'Mon 28 Dec', live: true, mode: 'Democracy',
      phase: 'Picking games · closes Sunday 27 December at 20:00', step: 1, opens: 'Wednesday 23 December at 20:00', closes: 'Sunday 27 December at 20:00', tablesBy: 'Monday 28 December by 17:00', coming: 43, comingWithoutSam: 42, picked: '40 of 43 have picked', games: 33, tablesLine: '13 tables of about 3',
      tableBuilding: 'Opens when picking closes, Sunday 27 December at 20:00',
      nominationsOpened: 'Opened on schedule, Tue 15 Dec 2026 at 09:00', nominationsClosed: 'Closed on schedule, Wed 23 Dec 2026 at 20:00',
      auditClose: 'Offering closed for Monday 28 December 2026; picking opened' },
    { id: '2026-12-31', day: 'Thursday', date: '31 December 2026', short: 'Thu 31 Dec', oneOff: true, venue: '[Second venue name]',
      phase: 'Offering games · picking opens Saturday 26 December at 20:00', step: 0, opens: 'Saturday 26 December at 20:00', limit: 16, coming: 16, full: true, fullLine: 'Full · 16 of 16 places', games: 8, hosts: 3 },
    { id: '2027-01-04', day: 'Monday', date: '4 January 2027', short: 'Mon 4 Jan', state: 'Skipped' },
    { id: '2027-01-11', day: 'Monday', date: '11 January 2027', short: 'Mon 11 Jan', state: 'Not open yet', notOpen: 'Not open yet: offering opens Tuesday 29 December at 09:00.' },
    /* The Ranked choice example (My picks only): its own data, no picks yet. */
    { id: '2027-01-18', day: 'Monday', date: '18 January 2027', short: 'Mon 18 Jan', mode: 'Ranked choice', games: 33, picks: 0, samPicks: [] }
  ];
  const night = id => nights.find(n => n.id === id);

  /* Monday 28 December: the 33 games offered. [name, host, players, time, complexity, type, mechanism] */
  const G = [
    ['Galactic Cruise', 'Hannah', '1–4', '60–150 min', 3.9, 'Strategy', 'Worker Placement'],
    ['Santa\'s Workshop (Second Edition)', 'Jasmine', '2–5', '60–90 min', 2.1, 'Family', 'Worker Placement'],
    ['Smartphone Inc.', 'Isaac', '1–5', '60–90 min', 3.2, 'Strategy', 'Simultaneous Action Selection'],
    ['Molly House', 'Bella B.', '3–5', '90–120 min', 2.9, 'Strategy', 'Hand Management'],
    ['Amun-Re', 'Mason', '3–5', '60–90 min', 2.9, 'Strategy', 'Auction/Bidding'],
    ['Luthier', 'Ethan', '1–4', '60–120 min', 3.4, 'Strategy', 'Worker Placement'],
    ['Greenwood', 'Bella B.', '1–4', '45–75 min', 2.6, 'Strategy', 'Tile Placement'],
    ['Planet Unknown', 'Alex', '1–6', '60–80 min', 2.6, 'Strategy', 'Tile Placement'],
    ['Lords of Waterdeep', 'Isaac', '2–5', '60–120 min', 2.5, 'Strategy', 'Worker Placement'],
    ['Terraforming Mars', 'Alex', '1–5', '120–150 min', 3.3, 'Strategy', 'Hand Management'],
    ['Cascadia', 'Daisy', '1–4', '30–45 min', 1.9, 'Family', 'Tile Placement'],
    ['Rebirth', 'Lily', '2–4', '45–60 min', 2.4, 'Strategy', 'Tile Placement'],
    ['Fromage', 'Callum', '1–4', '45–60 min', 2.3, 'Family', 'Worker Placement'],
    ['Mechs vs. Minions', 'Daisy', '2–4', '60–120 min', 2.4, 'Thematic', 'Cooperative Game'],
    ['Pandemic: Reign of Cthulhu', 'Freya', '1–4', '45–90 min', 2.5, 'Thematic', 'Cooperative Game'],
    ['Codenames: Critical Role Adventures', 'Alex', '2–8', '15–30 min', 1.3, 'Party', 'Communication Limits'],
    ['Flamme Rouge', 'Daisy', '2–6', '30–45 min', 1.7, 'Family', 'Hand Management'],
    ['The Fox Experiment', 'Isaac', '1–4', '60–90 min', 2.8, 'Strategy', 'Dice Rolling'],
    ['Glass Road', 'George', '1–4', '20–80 min', 2.9, 'Strategy', 'Hand Management'],
    ['Space Cadets', 'Hannah', '3–6', '90–120 min', 2.8, 'Thematic', 'Cooperative Game'],
    ['Sankoré: The Pride of Mansa Musa', 'Hannah', '2–4', '90–120 min', 3.8, 'Strategy', 'Worker Placement'],
    ['Salton Sea', 'Lily', '1–4', '60–120 min', 3.5, 'Strategy', 'Hand Management'],
    ['Salamandra', 'Callum', '1–4', '60–90 min', 3.0, 'Strategy', 'Hand Management'],
    ['Cosmoctopus', 'Freya', '1–4', '60–90 min', 2.6, 'Strategy', 'Engine Building'],
    ['Takenoko', 'Daisy', '2–4', '30–45 min', 1.9, 'Family', 'Tile Placement'],
    ['Looot', 'Freya', '2–4', '30–45 min', 1.9, 'Family', 'Tile Placement'],
    ['The Cost', 'Lily', '2–4', '60–90 min', 3.1, 'Strategy', 'Area Majority / Influence'],
    ['Forbidden Desert', 'Mason', '2–5', '30–45 min', 2.1, 'Family', 'Cooperative Game'],
    ['Camel Up', 'Mason', '3–8', '30–45 min', 1.5, 'Family', 'Betting and Bluffing'],
    ['WunderWaffen', 'Kieran', '2–4', '60–90 min', 2.9, 'Wargames', 'Dice Rolling'],
    ['Autobahn', 'Kieran', '1–4', '90–150 min', 3.6, 'Strategy', 'Network and Route Building'],
    ['Tammany Hall', 'Callum', '3–5', '90–120 min', 3.3, 'Strategy', 'Area Majority / Influence'],
    ['Hamlet: The Village Building Game', 'Kieran', '1–4', '60–90 min', 2.8, 'Strategy', 'Tile Placement']
  ];
  /* Art colours: one per game, the same on every board that draws game art. */
  const art = {
    'Galactic Cruise': '#3B4A5E', 'Santa\'s Workshop (Second Edition)': '#8E2E2E', 'Smartphone Inc.': '#2E7D5B', 'Cascadia': '#27AE60',
    'WunderWaffen': '#5E5A3B', 'Sankoré: The Pride of Mansa Musa': '#A6762E', 'Terraforming Mars': '#B5452E', 'Takenoko': '#7A5AA6',
    'Space Cadets': '#2E3E7A', 'Wingspan': '#4A7A8C', 'Azul': '#2E5E9E', 'Ticket to Ride': '#9E2E6E', 'Just One': '#C27C2E',
    'Pandemic': '#1F6E7A', 'Everdell': '#5E7A3B', 'Dixit': '#C2A22E', 'Heat: Pedal to the Metal': '#5A2E8E'
  };
  /* An offered game's host has given a tutorial link, except: */
  const NO_TUTORIAL = ['Sankoré: The Pride of Mansa Musa'];
  const weight = c => c < 2 ? 'Light' : c < 3 ? 'Medium' : 'Heavy';
  const toGame = r => ({ name: r[0], host: r[1], players: r[2], time: r[3], complexity: r[4], weight: weight(r[4]), type: r[5], mechanism: r[6], art: art[r[0]] || null,
    meta: 'Host ' + r[1] + ' · ' + r[2] + ' players · ' + r[3] + ' · Complexity ' + r[4].toFixed(1), tutorial: !NO_TUTORIAL.includes(r[0]) });
  const games = G.map(toGame);
  const game = n => games.concat(games31).find(g => g.name === n);

  /* Pick counts on the Night page (28 Dec, Sam coming): [1st, 2nd, 3rd], ok, points, who (1st–3rd). */
  const picks = {
    'Galactic Cruise': { c: [6, 2, 0], ok: 1, points: 22.5, who: 8, firsts: ['Bella N.', 'Hannah', 'Katie', 'Rory L.', 'Sam', 'William'], seconds: ['Grace', 'Maya'], thirds: [], oks: ['Eve'] },
    'Santa\'s Workshop (Second Edition)': { c: [5, 2, 3], ok: 0, points: 22, who: 10, firsts: ['Alex', 'Isla', 'Jasmine', 'Leo', 'Samuel'], seconds: ['Amber', 'Kieran'], thirds: ['Dylan', 'Quinn', 'Rory J.'] },
    'Smartphone Inc.': { c: [4, 3, 1], ok: 5, points: 21.5, who: 8, firsts: ['Chloe', 'Dylan', 'Nina', 'Tara'], seconds: ['Ethan', 'Katie', 'Mason'], thirds: ['Finn'] },
    'Cascadia': { c: [2, 0, 1], ok: 7, points: 10.5, who: 3, firsts: ['Callum', 'Oscar'], seconds: [], thirds: ['Tara'] }
  };
  /* While Sam is not coming: 42 coming, Galactic Cruise 1st 5 · who (7). */
  const picksWithoutSam = { 'Galactic Cruise': { c: [5, 2, 0], who: 7 } };

  /* Who's coming on 28 Dec, the rows drawn first. [name, hosting, [1st, 2nd, 3rd]] */
  const coming28 = [
    ['Hannah', true, ['Galactic Cruise', 'Sankoré: The Pride of Mansa Musa', 'Space Cadets']],
    ['Alex', true, ['Santa\'s Workshop (Second Edition)', 'Planet Unknown', 'Codenames: Critical Role Adventures']],
    ['Amber', false, ['Molly House', 'Santa\'s Workshop (Second Edition)', 'Pandemic: Reign of Cthulhu']],
    ['Chloe', false, ['Smartphone Inc.', 'Amun-Re', 'Salton Sea']],
    ['Daisy', true, ['Mechs vs. Minions', 'Flamme Rouge', 'Takenoko']],
    ['Olivia', false, []]
  ];
  const notPicked = ['Olivia', 'Priya K.', 'Violet'];
  /* Pick counts of the other games My picks draws. */
  Object.assign(picks, {
    'WunderWaffen': { c: [0, 1, 0], who: 1 }, 'Sankoré: The Pride of Mansa Musa': { c: [0, 2, 2], who: 4 },
    'Terraforming Mars': { c: [1, 1, 3], who: 5 }, 'Takenoko': { c: [0, 1, 3], who: 4 }, 'Camel Up': { c: [1, 0, 2], who: 3 }
  });
  /* Sheet view, 28 Dec: Host cards (nominations) and Participant cards (picks and "Also happy to play"), in host order. */
  const sheet28 = {
    hosts: [['Hannah', ['Galactic Cruise', 'Space Cadets', 'Sankoré: The Pride of Mansa Musa'], ''], ['Jasmine', ['Santa\'s Workshop (Second Edition)', '', ''], ''], ['Isaac', ['Smartphone Inc.', 'Lords of Waterdeep', 'The Fox Experiment'], ''], ['Alex', ['Planet Unknown', 'Terraforming Mars', 'Codenames: Critical Role Adventures'], '']],
    participants: [['Hannah', ['Galactic Cruise', 'Sankoré: The Pride of Mansa Musa', 'Space Cadets'], ''], ['Jasmine', ['Santa\'s Workshop (Second Edition)', 'The Fox Experiment', ''], 'Looot'], ['Isaac', ['Terraforming Mars', 'The Fox Experiment', 'Lords of Waterdeep'], 'Tammany Hall'], ['Alex', ['Santa\'s Workshop (Second Edition)', 'Planet Unknown', 'Codenames: Critical Role Adventures'], 'Greenwood, Terraforming Mars, Rebirth'], ['Sam', ['Galactic Cruise', 'WunderWaffen', 'Sankoré: The Pride of Mansa Musa'], 'Terraforming Mars'], ['Amber', ['Molly House', 'Santa\'s Workshop (Second Edition)', 'Pandemic: Reign of Cthulhu'], 'Luthier, Cascadia, Fromage']]
  };
  /* Host games: Hannah hosting 3 of 3 on 28 Dec. [game, players from, to, tutorial from last time, preferred] */
  const hostGames = {
    host: 'Hannah', label: 'Hosting · 3 ✓',
    mine: [['Galactic Cruise', 1, 4, true, true], ['Sankoré: The Pride of Mansa Musa', 2, 4, false, false], ['Space Cadets', 3, 6, true, false]],
    /* club: what the club already knows, shown at once. bgg: BoardGameGeek's others, added at the end. */
    search: { q: 'Cascadia',
      club: [{ name: 'Cascadia (2021)', meta: '1–4 players · 30–45 min · Complexity 1.9 · BGG 7.9', type: 'Family', want: 3, owners: 2 }],
      bgg: [{ name: 'Cascadia: Rolling Hills (2024)', meta: '1–4 players · 15–30 min · BGG 7.1', type: 'Family', want: 0, owners: 0 }, { name: 'Cascadia: Rolling Rivers (2024)', meta: '1–4 players · 15–30 min · BGG 7.2', type: 'Family', want: 0, owners: 0 }],
      countAsking: '1 of 1 game found.', count: '3 of 3 games found.', asking: 'Asking BoardGameGeek for more…' }
  };
  /* Sam's marks on 28 Dec. */
  /* Sam's marks on 28 Dec: Not for me is 2 games (Takenoko, Camel Up), so My picks reads "31 of 33" and
     "Show Not for me (2)". */
  const sam28 = { p1: 'Galactic Cruise', p2: 'WunderWaffen', p3: 'Sankoré: The Pride of Mansa Musa', ok: ['Terraforming Mars'], notForMe: ['Takenoko', 'Camel Up'], notForMeCount: 2 };
  /* Someone coming has either picks or any game, never both. These are the club's sheet's own words. */
  const anyGame = 'Any Game (No Preference)';
  /* Someone on any game may also say how heavy: one of the Complexity filter's bands. Any is no preference. */
  const anyGameOf = w => w === 'Any' ? anyGame : `Any Game (${w})`;
  /* Sam a moment earlier on 28 Dec: only a 3rd choice so far. The 1st and 2nd places are empty. */
  const sam28Third = Object.assign({}, sam28, { p1: '', p2: '' });
  /* Sam's Host card on 31 Dec: only Game 2 is filled. */
  const sheet31Sam = ['', 'Isle of Skye', ''];
  /* Sheet view host order. */
  const sheetOrder = ['Hannah', 'Jasmine', 'Isaac', 'Alex', 'Sam'];
  const hostCount = { Hannah: 3 };

  /* Thursday 31 December one-off. */
  const coming31 = [['Robin', true], ['Ellis', true], ['Isla', true], ['Sam'], ['Amber'], ['Chloe'], ['Martin'], ['Oscar'], ['Tara'], ['Finn'], ['Grace'], ['Maya'], ['Leo'], ['Quinn'], ['Nina'], ['William']];
  const G31 = [
    ['Wingspan', 'Robin', '1–5', '40–70 min', 2.5, 'Strategy', 'Engine Building'],
    ['Azul', 'Robin', '2–4', '30–45 min', 1.8, 'Abstract', 'Tile Placement'],
    ['Ticket to Ride', 'Robin', '2–5', '30–60 min', 1.8, 'Family', 'Network and Route Building'],
    ['Just One', 'Ellis', '3–7', '20 min', 1.0, 'Party', 'Communication Limits'],
    ['Pandemic', 'Ellis', '2–4', '45 min', 2.4, 'Strategy', 'Cooperative Game'],
    ['Everdell', 'Isla', '1–4', '40–80 min', 2.8, 'Strategy', 'Worker Placement'],
    ['Dixit', 'Isla', '3–6', '30 min', 1.2, 'Party', 'Storytelling'],
    ['Heat: Pedal to the Metal', 'Isla', '1–6', '30–60 min', 2.2, 'Family', 'Hand Management']
  ];
  const games31 = G31.map(toGame);

  /* Monday 14 December: the earlier night (tables out). [game, host, seated] */
  const tables14 = [
    ['Smartphone Inc.', 'Isaac', 5], ['Santa\'s Workshop (Second Edition)', 'Jasmine', 5], ['Molly House', 'Bella B.', 5],
    ['Galactic Cruise', 'Hannah', 4], ['Lords of Waterdeep', 'Callum', 5], ['Planet Unknown', 'Alex', 5],
    ['Pandemic: Reign of Cthulhu', 'Freya', 4], ['Amun-Re', 'Mason', 3], ['Cascadia', 'Daisy', 3], ['Mechs vs. Minions', 'Umar', 2]
  ];
  const noTable14 = ['Codenames: Critical Role Adventures', 'Terraforming Mars', 'Greenwood', 'Salamandra', 'Fromage', 'Flamme Rouge', 'Takenoko', 'Luthier', 'Cosmoctopus', 'Looot', 'Glass Road', 'Sankoré: The Pride of Mansa Musa', 'Space Cadets', 'The Fox Experiment', 'Tammany Hall', 'WunderWaffen', 'Hamlet: The Village Building Game', 'Autobahn', 'The Cost', 'Salton Sea', 'Rebirth'];
  const sam14 = { table: 4, game: 'Galactic Cruise', seatedBy: 'Robin' };
  /* Who sat at each 14 Dec table, host first (table n = index + 1). The 41 who came: everyone whose "last came" is
     14 Dec (Sam, Hannah, Amber, Rory L. and the 10 name-only members other than Sam and Robin), plus 27 other
     account holders. Names are as on the Night page: account first names, name-only first names. */
  const seats14 = [['Isaac', 'Chloe', 'Dylan', 'Kim', 'Gus'], ['Jasmine', 'Amber', 'Ivy', 'Kai', 'Leo'], ['Bella B.', 'Katie', 'Mia', 'Owen', 'Quinn'], ['Hannah', 'Sam', 'Maya', 'William'], ['Callum', 'Ethan', 'Ruby', 'Sue', 'Eve'], ['Alex', 'Finn', 'Zoe', 'Tom', 'George'], ['Freya', 'Harvey', 'Rory L.', 'Robin'], ['Mason', 'Jack', 'Nina'], ['Daisy', 'Oscar', 'Tara'], ['Umar', 'Kieran']];
  /* Hosts of the 14 Dec games with no table (everyone here came on 14 Dec). */
  const noTable14Hosts = { 'Codenames: Critical Role Adventures': 'Alex', 'Terraforming Mars': 'Alex', 'Greenwood': 'Bella B.', 'Salamandra': 'Callum', 'Fromage': 'Callum', 'Flamme Rouge': 'Daisy', 'Takenoko': 'Daisy', 'Luthier': 'Isaac', 'Cosmoctopus': 'Freya', 'Looot': 'Freya', 'Glass Road': 'George', 'Sankoré: The Pride of Mansa Musa': 'Hannah', 'Space Cadets': 'Hannah', 'The Fox Experiment': 'Isaac', 'Tammany Hall': 'Callum', 'WunderWaffen': 'Kieran', 'Hamlet: The Village Building Game': 'Kieran', 'Autobahn': 'Kieran', 'The Cost': 'Tara', 'Salton Sea': 'Tara', 'Rebirth': 'Tara' };
  /* Past nights list, newest first: [night, tables (0 = cancelled), people, games that ran (first)]. */
  /* Past nights search: hosts and players named for each night, in pastList order (EXAMPLE-DATA, Past nights list). */
  /* Names as Members shows them: a surname initial where two people share a first name (Bella B., Rory J.). */
  const pastWho = ['Isaac Hannah Jasmine Bella B. Sam', 'Hannah Daisy Jasmine Bella B. Sam', 'Isaac Alex Daisy Mason Sam Chloe Amber', '',
    'Hannah Bella N. Alex Grace Callum', 'Daisy Freya Callum Ruby Eve', 'Lily Callum Tom Nina', 'Kieran Mason Oscar Rory J.', 'Hannah Daisy Ivy Leo',
    'Isaac Daisy Katie Kai', 'George Freya Tara Zoe', 'Daisy Callum Sam', 'Isaac Mason Amber', 'Alex Daisy Chloe', 'Bella B. Callum Oscar',
    'Alex Freya Tara', 'Mason George Finn', 'Mason Daisy Nina', 'Lily Grace', 'Callum Daisy Leo', 'Kieran Mason Quinn', 'Ethan Daisy Maya',
    'Freya Isla', 'Kieran Callum William', 'Isaac Daisy Samuel', 'Isaac Alex Grace Finn', 'Alex Daisy Sam Jasmine'];
  const pastList = [
    ['Mon 14 December 2026', 10, 41, 'Smartphone Inc., Galactic Cruise, Molly House'], ['Mon 7 December 2026', 9, 38, 'Galactic Cruise, Cascadia, Santa\'s Workshop (Second Edition)'],
    ['Mon 30 November 2026', 10, 42, 'Smartphone Inc., Lords of Waterdeep, Planet Unknown'], ['Mon 23 November 2026', 0, 0, ''],
    ['Mon 16 November 2026', 8, 35, 'Space Cadets, Greenwood, Codenames: Critical Role Adventures'], ['Mon 9 November 2026', 9, 40, 'Mechs vs. Minions, Pandemic: Reign of Cthulhu, Salamandra'],
    ['Mon 2 November 2026', 7, 31, 'The Cost, Fromage'], ['Mon 26 October 2026', 8, 36, 'WunderWaffen, Camel Up'], ['Mon 19 October 2026', 9, 39, 'Sankoré: The Pride of Mansa Musa, Flamme Rouge'],
    ['Mon 12 October 2026', 8, 34, 'The Fox Experiment, Cascadia'], ['Mon 5 October 2026', 7, 30, 'Glass Road, Looot'], ['Mon 28 September 2026', 8, 33, 'Cascadia, Takenoko'],
    ['Mon 21 September 2026', 7, 29, 'Lords of Waterdeep, Camel Up'], ['Mon 14 September 2026', 8, 32, 'Terraforming Mars, Flamme Rouge'], ['Mon 7 September 2026', 7, 28, 'Greenwood, Fromage'],
    ['Mon 31 August 2026', 6, 26, 'Planet Unknown, Looot'], ['Mon 24 August 2026', 7, 29, 'Forbidden Desert, Glass Road'], ['Mon 17 August 2026', 6, 25, 'Amun-Re, Cascadia'],
    ['Mon 10 August 2026', 7, 27, 'Salton Sea, Rebirth'], ['Mon 3 August 2026', 6, 24, 'Tammany Hall, Takenoko'], ['Mon 27 July 2026', 6, 25, 'Autobahn, Camel Up'],
    ['Mon 20 July 2026', 7, 28, 'Luthier, Flamme Rouge'], ['Mon 13 July 2026', 6, 23, 'Cosmoctopus, Looot'], ['Mon 6 July 2026', 6, 24, 'Hamlet: The Village Building Game, Fromage'],
    ['Mon 29 June 2026', 5, 21, 'Smartphone Inc., Cascadia'], ['Mon 15 December 2025', 6, 27, 'Lords of Waterdeep, Codenames: Critical Role Adventures'], ['Mon 8 December 2025', 6, 25, 'Terraforming Mars, Takenoko']
  ];
  /* Collection cards: [game, players, time, complexity (null = not rated), types, mechanisms, owners, want to play]. */
  const collectionCards = [
    ['Cascadia', '1–4', '30–45 min', 1.9, ['Family'], ['Tile Placement', 'Pattern Building', 'Open Drafting'], ['Daisy', 'Robin'], ['Hannah', 'Alex', 'Isaac']],
    ['Carcassonne', '2–5', '30–45 min', 2.3, ['Family'], ['Tile Placement', 'Area Majority / Influence'], ['Jasmine'], ['Lily']],
    ['Isle of Skye', '2–5', '30–50 min', 2.2, ['Family', 'Strategy'], ['Tile Placement', 'Auction/Bidding'], ['Daisy'], ['Freya', 'Kieran']],
    ['Castles of Burgundy', '2–4', '30–90 min', 3.0, ['Strategy'], ['Tile Placement', 'Dice Rolling'], ['Mason', 'Callum'], ['Ethan', 'George', 'Bella B.', 'Chloe']],
    ['[Club-made game]', '3–6', '40 min', null, ['Family'], [], [], null, 'Daisy'],
    ['Kingdomino', '2–4', '15 min', 1.2, ['Family'], ['Tile Placement', 'Open Drafting'], ['Amber'], []]
  ];

  /* Members' BGG want-to-play lists: the 6 most wanted of 48 games, most wanted first, then by name: [game, who]. Games on a
     Collection card take that card's names. Sam has no BGG username, so is on none. */
  const wantedBy = { 'Wingspan': ['Amber', 'Freya', 'Harvey', 'Maya', 'William'], 'Azul': ['Finn', 'Katie', 'Lily', 'Violet'], 'Ticket to Ride': ['Dylan', 'Katie', 'Mason'] };
  collectionCards.forEach(c => { if (c[7] && c[7].length) wantedBy[c[0]] = c[7]; });
  const wants = { total: 48, top: Object.entries(wantedBy).sort((a, b) => b[1].length - a[1].length || a[0].localeCompare(b[0])).slice(0, 6) };

  /* Past nights: 27 in the club's history, newest first. Figures exist only for the nights EXAMPLE-DATA gives. */
  const pastNights = {
    total: 27,
    from: 'Mon 29 June 2026', to: 'Mon 14 December 2026', sheet: ['Mon 15 December 2025', 'Mon 8 December 2025'],
    home: 'Last: Mon 14 December 2026, 10 tables',
    rows: [
      { date: 'Mon 14 December 2026', line: '10 tables · 41 people · 31 games offered' },
      { date: 'Mon 7 December 2026', line: '9 tables · 38 people · 29 games offered' },
      { date: 'Mon 30 November 2026', line: '10 tables · 42 people · 33 games offered' },
      { date: 'Mon 23 November 2026', line: 'Cancelled' }
    ],
    older: [
      { date: 'Mon 15 December 2025', games: ['Lords of Waterdeep', 'Codenames: Critical Role Adventures'] },
      { date: 'Mon 8 December 2025', games: ['Terraforming Mars', 'Takenoko'], people: ['Alex', 'Daisy', 'Sam', 'Jasmine'] }
    ]
  };

  /* Build tables, 28 Dec once picking has closed: the same on desktop and phone. */
  const build = {
    status: '13 of 14 tables', tables: 13, seated: 40, notSeated: ['Olivia', 'Priya K.', 'Zach'], firsts: '19 got their 1st choice', firstsN: 19,
    problems: ['Olivia is not seated', 'Priya K. is not seated', 'Zach is not seated'], publish: 'Publish (3 problems)', method: 'Points (Borda)',
    history: [['10:09', 'Points (Borda), on the board'], ['10:09', 'By hand · Cleared'], ['10:08', 'Points (Borda) · 13 tables · 40 seated · 19 got their 1st choice']]
  };
  /* Build tables list (28 Dec, all 43 ballots once picking closes): per game [1st, 2nd, 3rd, OK, runs]. Sam is in the
     place of the old example "Rosie". Hosts are the game's host (first name). */
  build.ballots = {
    'Galactic Cruise': [['Bella N.', 'Katie', 'Hannah', 'Rory L.', 'Sam', 'William'], ['Grace', 'Maya'], [], ['Eve'], 1],
    'Santa\'s Workshop (Second Edition)': [['Alex', 'Isla', 'Jasmine', 'Leo', 'Samuel'], ['Amber', 'Kieran'], ['Dylan', 'Quinn', 'Rory J.'], [], 1],
    'Smartphone Inc.': [['Chloe', 'Dylan', 'Nina', 'Tara'], ['Ethan', 'Katie', 'Mason'], ['Finn'], ['Bella N.', 'Ben', 'Eve', 'Isla', 'Yasmin'], 0],
    'Molly House': [['Amber', 'Grace', 'Quinn', 'Zach'], ['Bella B.'], [], ['Ben', 'Dylan', 'Katie', 'Maya'], 0],
    'Amun-Re': [['Harvey', 'Mason'], ['Bella N.', 'Chloe', 'Finn'], ['Priya K.'], ['Yasmin'], 1],
    'Luthier': [['Ethan', 'Kieran', 'Maya'], ['Dylan'], [], ['Amber', 'Eve', 'George', 'Katie', 'Yasmin'], 1],
    'Greenwood': [['Bella B.', 'Eve'], ['Quinn', 'Tara'], ['Ethan'], ['Alex', 'Bella N.', 'Leo', 'Maya'], 1],
    'Planet Unknown': [[], ['Alex', 'Eve', 'Umar', 'Violet', 'Yasmin'], ['Callum', 'Isla'], [], 1],
    'Lords of Waterdeep': [['Finn', 'Priya K.'], ['George'], ['Isaac', 'Zach'], ['Eve', 'Katie', 'Leo'], 0],
    'Terraforming Mars': [['Isaac'], ['Zach'], ['Jack', 'Katie', 'Kieran'], ['Alex', 'Eve', 'Finn', 'George', 'Leo', 'Sam'], 0],
    'Cascadia': [['Callum', 'Oscar'], [], ['Tara'], ['Amber', 'Ethan', 'George', 'Isla', 'Jack', 'Mason', 'Umar'], 0],
    'Rebirth': [[], ['Priya I.', 'Rory L.', 'Samuel'], ['Lily'], ['Alex', 'Ben', 'George', 'Maya'], 1],
    'Fromage': [[], ['Oscar', 'Rory J.'], ['Mason', 'Rory L.'], ['Amber', 'Eve', 'George', 'Yasmin'], 0],
    'Mechs vs. Minions': [['Daisy', 'Umar'], [], ['Nina'], ['Grace', 'Isla'], 1],
    'Pandemic: Reign of Cthulhu': [['Olivia'], ['Freya'], ['Amber', 'George'], ['Eve', 'Priya I.'], 0],
    'Codenames: Critical Role Adventures': [['Jack'], ['Priya K.'], ['Alex', 'Grace'], ['Dylan', 'Mason'], 0],
    'Flamme Rouge': [['Rory J.'], ['Daisy'], [], ['Freya', 'George', 'Priya I.', 'Umar', 'Violet'], 0],
    'The Fox Experiment': [[], ['Isaac', 'Jasmine'], ['Priya I.'], ['Eve', 'George', 'Mason', 'Rory J.', 'Yasmin'], 1],
    'Glass Road': [['George'], ['Jack', 'Nina'], [], ['Rory J.'], 1],
    'Space Cadets': [['Ben', 'Priya I.'], [], ['Hannah'], [], 0],
    'Sankoré: The Pride of Mansa Musa': [[], ['Hannah', 'William'], ['Eve', 'Sam'], ['Bella N.', 'Yasmin'], 0],
    'Salton Sea': [[], ['Leo', 'Lily'], ['Chloe', 'Maya'], ['Eve', 'George'], 0],
    'Salamandra': [['Yasmin'], ['Callum'], ['Oscar'], ['Bella N.'], 1],
    'Cosmoctopus': [['Freya'], ['Harvey'], [], ['George', 'Priya I.', 'Yasmin'], 1],
    'Takenoko': [[], ['Isla'], ['Daisy', 'Umar', 'Violet'], ['George'], 0],
    'Looot': [[], [], ['Freya', 'Harvey', 'William'], ['George', 'Jasmine', 'Umar', 'Violet'], 0],
    'The Cost': [['Lily'], [], ['Leo', 'Yasmin'], [], 0],
    'Forbidden Desert': [[], ['Ben', 'Olivia'], ['Samuel'], [], 0],
    'Camel Up': [['Violet'], [], ['Ben', 'Olivia'], [], 0],
    'WunderWaffen': [[], ['Sam'], [], [], 0],
    'Autobahn': [[], [], ['Bella N.'], ['George'], 1],
    'Tammany Hall': [[], [], [], ['Isaac'], 0],
    'Hamlet: The Village Building Game': [[], [], ['Bella B.'], [], 0]
  };
  /* The build on the board: 13 tables, 40 seated, 3 not seated (Olivia, Priya K., Zach). No table seats only its host.
     19 got their 1st choice (hosts seated at their own 1st choice count): Galactic Cruise 4, Santa's Workshop 4,
     Amun-Re 2, Luthier 2, Greenwood 2, Mechs vs. Minions 2, Glass Road 1, Salamandra 1, Cosmoctopus 1. */
  build.seating = {
    'Galactic Cruise': ['Hannah', 'Sam', 'William', 'Katie'], 'Santa\'s Workshop (Second Edition)': ['Jasmine', 'Samuel', 'Isla', 'Leo', 'Amber'],
    'Amun-Re': ['Mason', 'Harvey', 'Chloe', 'Finn'], 'Luthier': ['Ethan', 'Maya', 'Dylan'], 'Greenwood': ['Bella B.', 'Eve', 'Quinn', 'Tara'],
    'Planet Unknown': ['Alex', 'Violet'], 'Rebirth': ['Lily', 'Rory L.', 'Ben'], 'Mechs vs. Minions': ['Daisy', 'Umar', 'Grace'],
    'The Fox Experiment': ['Isaac', 'Rory J.'], 'Glass Road': ['George', 'Nina', 'Jack'], 'Salamandra': ['Callum', 'Yasmin', 'Oscar'],
    'Cosmoctopus': ['Freya', 'Priya I.'], 'Autobahn': ['Kieran', 'Bella N.']
  };
  /* Newcomers on 28 Dec: their first night (neither came before). */
  build.newcomers = ['Ben', 'Violet'];
  build.keepApart = [['Zach', 'Oscar']];
  /* What-if on Build tables: Olivia and Priya K. are on any game, so have no ballots. Points (Borda) seats both after everyone with
     picks; the organiser has since moved Priya K. back to Not seated. */
  build.anyGame = { people: ['Olivia', 'Priya K.'], weight: { Olivia: 'Any', 'Priya K.': 'Light' }, auto: { Olivia: 'Amun-Re', 'Priya K.': 'Rebirth' }, movedBack: ['Priya K.'], notForMe: { 'Priya K.': ['Autobahn'] } };
  /* Spare seats, once the 28 Dec tables are out as built: 16 at 10 tables. Who goes first: no seat, or they aren't hosting, made picks and none of them is running. Zach chooses first. */
  build.spare = { first: ['Ben', 'Olivia', 'Priya K.', 'Zach'], chosen: ['Zach', 'Planet Unknown'] };
  build.methods = [['By hand', 'You seat everyone yourself; nothing is placed for you.'], ['Points (Borda)', 'Each pick scores points by rank; people are seated round by round, first choices first.'], ['Runoff (STV)', 'Games with too few picks drop out and the people who picked them move to their next choice, until every table is full.']];
  /* This night's policies: the one set of names on Policies, captured when the night opened. */
  const policyNames = { keepApart: 'Apply keep-apart pairs', newcomersHeavy: 'Keep newcomers off heavy games (weight 3.0 or more, unless they ranked it or asked for heavy)', size: 'Prefer tables of at least' };
  /* This night's own numbers: a heavy game is this weight or more, and the fewest players a table should have. */
  build.heavyFrom = 3.0; build.fewest = 3;
  build.policies = { note: 'Captured when this night opened. Change them on Policies.', list: [policyNames.keepApart + ' (hard)', policyNames.newcomersHeavy, policyNames.size + ' ' + build.fewest] };
  build.policyNames = policyNames;

  /* Collection. */
  const collection = {
    total: '2,730 games', filtered: '31 of 2,730 games',
    others: [['Carcassonne', '2–5', '30–45 min', 2.3, 'Family'], ['Isle of Skye', '2–5', '30–50 min', 2.2, 'Family, Strategy'], ['Castles of Burgundy', '2–4', '30–90 min', 3.0, 'Strategy'], ['Kingdomino', '2–4', '15 min', 1.2, 'Family'], ['[Club-made game]', '3–6', '40 min', null, 'Family']],
    owners: ['Daisy', 'Jasmine', 'Mason', 'Robin']
  };
  const gameTypes = ['Strategy', 'Family', 'Party', 'Thematic', 'Abstract', 'Wargames', 'Customizable', 'Children\'s'];

  /* System admins and emails. */
  const admins = ['Martin', 'Robin'];
  const emails = { samSignIn: 'sam@example.org', samNotify: 'sam.games@example.net', club: 'hello@southsideboardgames.example' };
  emails.martin = 'martin@example.org';
  emails.robin = 'robin@example.org';
  emails.sendFrom = 'nights@southsideboardgames.example';
  /* Email setup (Email page): on. */
  const emailSetup = { server: 'smtp.example-mail.com', port: '587', sendFrom: 'nights@southsideboardgames.example', on: true };
  /* Backups (Backups page), newest first: [taken, how, size]. */
  const backups = {
    schedule: { often: 'Weekly', on: 'Tuesday', keep: 30, next: 'Tuesday 29 December 2026' },
    list: [['Tue 22 Dec 2026, 03:00', 'Scheduled', '2.3 MB'], ['Tue 15 Dec 2026, 03:00', 'Scheduled', '2.2 MB'], ['Fri 11 Dec 2026, 16:22', 'Taken by Martin', '2.1 MB'], ['Tue 8 Dec 2026, 03:00', 'Scheduled', '2.1 MB'], ['Tue 1 Dec 2026, 03:00', 'Scheduled', '2.0 MB'], ['Tue 24 Nov 2026, 03:00', 'Scheduled', '1.9 MB']]
  };
  /* Import and Export files. */
  const files = { importFile: 'club-history.json · 1.8 MB', exportFile: 'south-side-board-games-2026-12-24-190000Z.json' };
  /* The canvas's "today": Thursday 24 December 2026, after the last audit entry; the export file is named for it. */

  /* Stats: the Democracy view, last 4 weeks (organisers only). */
  const stats = {
    updated: '24 December 2026, 20:00',
    noBgg: 'No BGG collection linked · Link your BGG username in My account to see this.',
    /* Stats figures (EXAMPLE-DATA, Stats): club by year, Robin's own (2026), Robin's collection (2026).
       Nights, plays, tables a night, attendance and busiest come from the Past nights list (pastList). */
    club: {
      '2026': { nights: 24, plays: 177, unique: 33, avg: '7.4',
        most: [['Cascadia', 14], ['Santa\'s Workshop (Second Edition)', 13], ['Smartphone Inc.', 12], ['Galactic Cruise', 11], ['Lords of Waterdeep', 10], ['Planet Unknown', 10], ['Molly House', 9], ['Amun-Re', 8], ['Mechs vs. Minions', 7], ['Takenoko', 7]],
        wanted: [['Galactic Cruise', 212], ['Santa\'s Workshop (Second Edition)', 198], ['Smartphone Inc.', 176], ['Molly House', 150], ['Planet Unknown', 141], ['Sankoré: The Pride of Mansa Musa', 133], ['Cascadia', 120], ['Terraforming Mars', 104]],
        nominated: [['Cascadia', 24], ['Takenoko', 23], ['Galactic Cruise', 22], ['Santa\'s Workshop (Second Edition)', 22], ['Smartphone Inc.', 21]],
        /* Every one of the 33 games offered in 2026 got at least one table (each is in the Past nights list). */
        neverRun: [], neverRunNone: 'None: every game offered in 2026 got at least one table.',
        gems: [['Sankoré: The Pride of Mansa Musa', 8.9, 1], ['Space Cadets', 7.4, 2], ['Luthier', 6.8, 1], ['Glass Road', 6.1, 2], ['Rebirth', 5.5, 1]],
        /* 23 = the 33 games run in 2026 less the 10 first run in 2025. */
        newCount: 23, newGames: ['The Cost', 'WunderWaffen', 'Sankoré: The Pride of Mansa Musa', 'The Fox Experiment', 'Greenwood', 'Salton Sea', 'Rebirth', 'Tammany Hall'],
        pick: [46, 23, 14, 17],
        att: [['29 Jun', 21], ['6 Jul', 24], ['13 Jul', 23], ['20 Jul', 28], ['27 Jul', 25], ['3 Aug', 24], ['10 Aug', 27], ['17 Aug', 25], ['24 Aug', 29], ['31 Aug', 26], ['7 Sep', 28], ['14 Sep', 32], ['21 Sep', 29], ['28 Sep', 33], ['5 Oct', 30], ['12 Oct', 34], ['19 Oct', 39], ['26 Oct', 36], ['2 Nov', 31], ['9 Nov', 40], ['16 Nov', 35], ['30 Nov', 42], ['7 Dec', 38], ['14 Dec', 41]], busiest: '42 people (Mon 30 Nov 2026)',
        weight: [['Jun', 2.6], ['Jul', 2.5], ['Aug', 2.6], ['Sep', 2.7], ['Oct', 2.6], ['Nov', 2.8], ['Dec', 2.9]],
        hosts: [['Daisy', 22], ['Hannah', 20], ['Isaac', 19], ['Alex', 17], ['Jasmine', 15]],
        streaks: [['Cascadia', 9, 'Sep–Nov 2026'], ['Santa\'s Workshop (Second Edition)', 6, 'Oct–Nov 2026'], ['Smartphone Inc.', 5, 'Jul–Aug 2026']] },
      /* 2025: the two one-off nights from the sheet, 6 tables each. The games that ran: 8 Dec Terraforming Mars,
         Takenoko, Camel Up, Forbidden Desert, Flamme Rouge, Amun-Re; 15 Dec Lords of Waterdeep, Codenames: Critical
         Role Adventures, Santa's Workshop (Second Edition), Glass Road, Takenoko, Flamme Rouge. Cards with no 2025
         figures show their sentence in none. Takenoko and Flamme Rouge ran on both nights, so each has a streak of 2. */
      '2025': { nights: 2, plays: 12, unique: 10, avg: '6.0',
        ran: { 'Mon 8 December 2025': ['Terraforming Mars', 'Takenoko', 'Camel Up', 'Forbidden Desert', 'Flamme Rouge', 'Amun-Re'], 'Mon 15 December 2025': ['Lords of Waterdeep', 'Codenames: Critical Role Adventures', 'Santa\'s Workshop (Second Edition)', 'Glass Road', 'Takenoko', 'Flamme Rouge'] },
        most: [['Takenoko', 2], ['Flamme Rouge', 2], ['Terraforming Mars', 1], ['Lords of Waterdeep', 1], ['Codenames: Critical Role Adventures', 1], ['Camel Up', 1], ['Forbidden Desert', 1], ['Amun-Re', 1], ['Santa\'s Workshop (Second Edition)', 1], ['Glass Road', 1]],
        wanted: [['Terraforming Mars', 9], ['Takenoko', 7], ['Lords of Waterdeep', 6], ['Codenames: Critical Role Adventures', 4]],
        pick: [50, 25, 0, 25], att: [['8 Dec 2025', 25], ['15 Dec 2025', 27]], busiest: '27 people (Mon 15 Dec 2025)', weight: [['Dec', 2.3]], newCount: 10,
        newGames: ['Lords of Waterdeep', 'Codenames: Critical Role Adventures', 'Santa\'s Workshop (Second Edition)', 'Glass Road', 'Terraforming Mars', 'Takenoko', 'Camel Up', 'Forbidden Desert', 'Flamme Rouge', 'Amun-Re'],
        nominated: null, neverRun: null, gems: null, hosts: null, streaks: [['Takenoko', 2, 'Dec 2025'], ['Flamme Rouge', 2, 'Dec 2025']],
        none: { nominated: 'No games offered in 2025.', gems: 'None yet.', hosts: 'No hosts recorded in 2025.' } }
    },
    me: { who: 'Robin', nights: 22, longest: 12, current: 3, plays: 22, unique: 15, h: 3, fives: 1, tens: 0,
      top: [['Cascadia', 5], ['Planet Unknown', 3], ['Lords of Waterdeep', 3], ['Amun-Re', 2], ['Takenoko', 2]],
      voted: 20, pick: [50, 21, 13, 16], offered: 12, run: 8, hit: 67, hosted: 8,
      with: [['Daisy', 9], ['Hannah', 7], ['Isla', 6], ['Amber', 5], ['Chloe', 4]],
      newCount: 11, newGames: ['Galactic Cruise', 'Molly House', 'Rebirth', 'Fromage', 'Glass Road', 'Looot'],
      wish: [['Sankoré: The Pride of Mansa Musa', 6], ['Terraforming Mars', 4], ['Space Cadets', 3], ['Luthier', 2], ['The Cost', 1]],
      weight: { you: 2.7, club: 2.6, pct: 58, ends: 'Heaviest: Galactic Cruise 3.9 · lightest: Codenames: Critical Role Adventures 1.3.',
        /* By month, 2026. */
        months: [['Jun', 2.5], ['Jul', 2.6], ['Aug', 2.6], ['Sep', 2.7], ['Oct', 2.7], ['Nov', 2.9], ['Dec', 2.9]] } },
    myCollection: {
      /* 2026 tables, the same as the club's Most played; Cascadia on 14 Dec was hosted by Daisy. */
      played: [['Cascadia', 14, 'Mon 14 Dec 2026', false], ['Planet Unknown', 10, 'Mon 14 Dec 2026', false], ['Takenoko', 7, 'Mon 30 Nov 2026', false]],
      /* Points from the 28 Dec ballots (1st 3 · 2nd 2 · 3rd 1 · OK 0.5); "Wanted by" names the 1st–3rd picks. */
      demand: [['Planet Unknown', '12 pts', 'Alex, Eve, Umar, Violet, Yasmin, Callum, Isla'], ['Cascadia', '10.5 pts', 'Callum, Oscar, Tara'], ['Takenoko', '5.5 pts', 'Isla, Daisy, Umar, Violet']],
      never: ['Wingspan', 'Azul', 'Ticket to Ride'].map(g => [g, wantedBy[g].length]),
      tip: '3 people picked Cascadia for Monday 28 December and you own it. Wingspan has never had a table here and 5 people want to play it.' }
  };

  /* AI assistant prompts. */
  const aiPrompts = ['Sign me up for Monday and pick Galactic Cruise first, Cascadia second.', 'I\'ll bring Takenoko on Monday.'];
  aiPrompts.general = 'What\'s on at the next club night, and am I signed up?';
  aiPrompts.server = '[site]/mcp';

  /* Audit trail: 21 entries, the 11 named entries and the 10 name-only sign-ups, newest first: the backup comes after the two sign-ups of Fri 11 Dec. An entry with no kind is under All only. */
  const audit = {
    total: 21,
    nameOnlySignup: 'Signed up {name} (name only) for Monday 14 December 2026',
    kinds: ['Club link change', 'Done for someone else', 'Organiser override', 'Step change', 'Settings change'],
    /* The 11 named entries, newest first: [when, who, how, kind, what]. The 10 name-only sign-ups follow the first 10; the backup comes after the two of Fri 11 Dec. */
    entries: [
      ['Thu 24 Dec 2026, 19:20', 'Robin', 'Website', 'Settings change', 'Changed the participant limit of Thursday 31 December 2026 to 16'],
      ['Wed 23 Dec 2026, 20:00', 'The schedule', 'Automatic', 'Step change', 'Offering closed for Monday 28 December 2026; picking opened'],
      ['Thu 17 Dec 2026, 10:12', 'Robin', 'Website', 'Settings change', 'Changed the table limit to 14'],
      ['Thu 17 Dec 2026, 09:40', 'Robin', 'Website', 'Done for someone else', 'For Priya K.: signed up for Monday 28 December 2026'],
      ['Wed 16 Dec 2026, 21:14', 'Someone on the club link', 'Club link', 'Club link change', 'Signed up Olivia for Monday 28 December 2026'],
      ['Tue 15 Dec 2026, 09:00', 'The schedule', 'Automatic', 'Step change', 'Offering opened for Monday 28 December 2026'],
      ['Mon 14 Dec 2026, 21:12', 'Robin', 'Website', '', 'Published 10 tables for Monday 14 December 2026'],
      ['Mon 14 Dec 2026, 21:05', 'Robin', 'AI assistant', 'Organiser override', 'Seated Sam at Galactic Cruise (Table 4), Monday 14 December 2026'],
      ['Sun 13 Dec 2026, 20:00', 'The schedule', 'Automatic', 'Step change', 'Picking closed for Monday 14 December 2026'],
      ['Sun 13 Dec 2026, 12:02', 'Robin', 'Website', 'Settings change', 'Changed points to 1st 3 · 2nd 2 · 3rd 1 · OK 0.5'],
      ['Fri 11 Dec 2026, 16:22', 'Martin', 'Website', '', 'Took a backup']
    ],
    /* The day each of the 10 other name-only members signed up for 14 Dec (two a day, newest first). */
    signupDays: ['Fri 11', 'Thu 10', 'Wed 9', 'Tue 8', 'Mon 7']
  };

  /* Members: the 46 accounts and who is new (4 new: Ben and Violet, whose first night is 28 Dec, and name-only Kai Turner and Zoe Palmer). */
  const members = {
    accounts: ['Martin', 'Robin', 'Sam', 'Alex', 'Amber', 'Bella B.', 'Bella N.', 'Ben', 'Callum', 'Chloe', 'Daisy', 'Dylan', 'Ethan', 'Eve', 'Finn', 'Freya', 'George', 'Grace', 'Hannah', 'Harvey', 'Isaac', 'Isla', 'Jack', 'Jasmine', 'Katie', 'Kieran', 'Leo', 'Lily', 'Mason', 'Maya', 'Nina', 'Olivia', 'Oscar', 'Priya I.', 'Priya K.', 'Quinn', 'Rory J.', 'Rory L.', 'Samuel', 'Tara', 'Umar', 'Violet', 'William', 'Yasmin', 'Zach', 'Ellis'],
    organisers: ['Martin', 'Robin'],
    newAccounts: ['Ben', 'Violet'],
    newNameOnly: ['Kai Turner', 'Zoe Palmer']
  };

  /* Who picked each game on 28 Dec, from picks: [name, which pick]. Each person picks at most a 1st, a 2nd and a 3rd, plus any number of OK. */
  const whoPicked = {};
  Object.keys(picks).forEach(g => { const p = picks[g]; if (!p || !p.firsts) return;
    const me = n => n === 'Sam' ? 'You · Sam' : n;
    whoPicked[g] = [].concat(p.firsts.map(n => [me(n), '1st']), (p.seconds || []).map(n => [me(n), '2nd']), (p.thirds || []).map(n => [me(n), '3rd'])); });

  whoPicked['Wingspan'] = [['Robin', '1st']]; /* 31 December: Robin's own games stand in as Robin's picks. */
  return { policyNames, whoPicked, club, people, roles, organiseMenu, adminMenu, counts, nameOnly, nameOnlyMatching, nameOnlyExample, help, notifyTypes, reminders, notifyHelp, notifyTypesOrganiser, notifyTypesNameOnly, oneOffs2025, join, series, nights, night,
    games, games31, wants, game, art, weight, picks, picksWithoutSam, coming28, notPicked, sam28, anyGame, anyGameOf, sam28Third, sheet31Sam, sheetOrder, hostCount, coming31,
    tables14, noTable14, sam14, pastNights, build, collection, gameTypes, admins, emails, stats, aiPrompts, audit, members,
    seats14, noTable14Hosts, pastList, pastWho, collectionCards, emailSetup, backups, files, sheet28, hostGames };
})();
