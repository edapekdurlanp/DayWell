/**
 * DayWell's postman. It runs in a Google account (https://script.google.com) and does two things for the server:
 *
 * - It sends mails. Free servers block the ports for mail, but this script is called over HTTPS.
 * - It is an alarm clock. A free server falls asleep when nobody visits it, so the script calls it shortly before
 *   the next reminder is due.
 *
 * How to set it up is written in the README under "Yayına alma".
 */

const MINUTE = 60 * 1000
const WEEK = 7 * 24 * 60 * MINUTE

/** Run this once in the editor. Google asks for the permissions, and the secret for the server appears in the log. */
function setUp() {
  const properties = PropertiesService.getScriptProperties()
  const secret = properties.getProperty('secret') || Utilities.getUuid()
  properties.setProperty('secret', secret)

  console.log(`Email__GoogleScriptSecret = ${secret}`)
  console.log(`Mails left for today: ${MailApp.getRemainingDailyQuota()}`)
}

/** For a look with the browser. If this text appears, the server can reach the script too. */
function doGet() {
  return ContentService.createTextOutput('DayWell mailer: ready')
}

/** The server sends {secret, mail} or {secret, wakeUp}. Google answers every call with the status 200, so errors are in the text. */
function doPost(event) {
  try {
    const { secret, mail, wakeUp } = JSON.parse(event.postData.contents)

    if (!secret || secret !== PropertiesService.getScriptProperties().getProperty('secret')) {
      return answer('wrong secret')
    }

    if (mail) {
      return answer(send(mail))
    }

    setAlarm(Date.parse(wakeUp.at), wakeUp.url)
    return answer(null)
  } catch (error) {
    // The details can contain an address. They stay here and do not go to the log of the server.
    console.error(error)
    return answer('failed')
  }
}

function answer(error) {
  return ContentService.createTextOutput(JSON.stringify({ ok: !error, error })).setMimeType(ContentService.MimeType.JSON)
}

/** Returns what went wrong, or null. */
function send(mail) {
  // MailApp would read "a@example.com,b@example.com" as two recipients.
  if (!/^[^\s@,;:<>()[\]"\\]+@[^\s@,;:<>()[\]"\\]+$/.test(mail.to)) {
    return 'not one address'
  }

  // The server asks again when an answer takes too long. The mail itself should still arrive only once.
  const digest = Utilities.computeDigest(Utilities.DigestAlgorithm.SHA_256, JSON.stringify(mail), Utilities.Charset.UTF_8)
  const key = Utilities.base64Encode(digest)
  const sent = CacheService.getScriptCache()

  if (sent.get(key)) {
    return null
  }

  if (MailApp.getRemainingDailyQuota() < 1) {
    return 'daily limit reached'
  }

  MailApp.sendEmail({ to: mail.to, subject: mail.subject, body: mail.text, htmlBody: mail.html, name: mail.from })
  sent.put(key, 'sent', 6 * 60 * 60)
  return null
}

/** There is only one alarm. A new one replaces it. */
function setAlarm(at, url) {
  PropertiesService.getScriptProperties().setProperties({ alarmAt: String(at), alarmUrl: url })
  startTimer(at)
}

function startTimer(at) {
  stopTimers()

  // An alarm that is far away is reached in steps of a week.
  const wait = Math.min(Math.max(at - Date.now(), 1000), WEEK)
  ScriptApp.newTrigger('ring').timeBased().after(wait).create()
}

/** Triggers that have run stay in the list, and there is only room for 20. */
function stopTimers() {
  ScriptApp.getProjectTriggers().forEach((trigger) => ScriptApp.deleteTrigger(trigger))
}

/** Google calls this when the timer has run out. */
function ring() {
  const { alarmAt, alarmUrl } = PropertiesService.getScriptProperties().getProperties()

  if (Number(alarmAt) - Date.now() > MINUTE) {
    startTimer(Number(alarmAt))
    return
  }

  stopTimers()

  // The first call wakes the server up, which can take longer than a call may last.
  for (let attempt = 0; attempt < 4; attempt++) {
    try {
      if (UrlFetchApp.fetch(alarmUrl, { muteHttpExceptions: true }).getContentText() === 'ok') {
        return
      }
    } catch (error) {
      console.warn(error)
    }

    Utilities.sleep(10 * 1000)
  }
}
