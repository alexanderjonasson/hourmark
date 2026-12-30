import { expect, test } from '@playwright/test'

/** The day in Sweden a number of days ago as 2026-12-30, which is what the API counts with. */
const daysAgo = (days: number) =>
  new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Stockholm' }).format(Date.now() - days * 24 * 60 * 60 * 1000)

test('a visitor tries the demo, creates an account and gets a first forecast and lets a driver in', async ({
  page,
  browser,
}) => {
  await page.goto('/')
  await page.getByRole('link', { name: 'just look at the demo' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Brake inspection on Dumper is')
  await page.getByLabel('Hours on Excavator').fill('1235')
  await expect(page.getByText('Not saved in the demo')).toBeVisible()
  await expect(page.getByRole('button')).toHaveCount(0)

  await page.getByRole('link', { name: 'Use it with your own machines' }).click()
  await page.getByRole('button', { name: 'I need an account' }).click()
  await page.getByLabel('Email').fill(`${crypto.randomUUID()}@example.com`)
  await page.getByLabel('Password').fill('correct horse battery')
  await page.getByRole('button', { name: 'Create account' }).click()

  await page.getByLabel('Name').fill('Excavator')
  await page.getByRole('button', { name: 'Add machine' }).click()
  await page.getByRole('textbox', { name: 'Service' }).fill('Engine oil')
  await page.getByLabel('Every (hours)').fill('250')
  await page.getByRole('button', { name: 'Add plan' }).click()
  await expect(page.getByText('Engine oil is added.')).toBeVisible()

  // 140 hours in 28 days is 5 a day. The service counts from the first reading, so 110 hours or 22 days are left.
  for (const [days, hours] of [
    [29, 1060],
    [1, 1200],
  ] as const) {
    await page.getByLabel('Hours on Excavator').fill(String(hours))
    await page.getByLabel('Date of the reading').fill(daysAgo(days))
    await page.getByRole('button', { name: 'Save' }).click()
    await expect(page.getByText(`${hours} h is saved.`)).toBeVisible()
  }
  await expect(page.getByRole('button', { name: /^Engine oil about .*, 110 hours left/ })).toBeVisible()

  await page.getByRole('button', { name: /^Engine oil/ }).click()
  await page.getByRole('button', { name: 'Mark as done', exact: true }).click()
  await expect(page.getByRole('button', { name: /^Engine oil about .*, 250 hours left/ })).toBeVisible()

  await page.getByRole('link', { name: 'Drivers' }).click()
  await page.getByRole('button', { name: 'Invite a driver' }).click()
  const link = await page.getByLabel('Link to send to the driver').inputValue()

  const driver = await (await browser.newContext()).newPage()
  await driver.goto(link)
  await driver.getByLabel('Email').fill(`${crypto.randomUUID()}@example.com`)
  await driver.getByLabel('Password').fill('correct horse battery')
  await driver.getByRole('button', { name: 'Create account' }).click()
  await driver.getByRole('button', { name: 'Accept' }).click()
  await driver.getByLabel('Hours on Excavator').fill('1210')
  await driver.getByRole('button', { name: 'Save' }).click()
  await expect(driver.getByText('Engine oil', { exact: true }).first()).toBeVisible()
  await expect(driver.getByText('Mark as done')).toHaveCount(0)
  await expect(driver.getByText('1210 h is saved.')).toBeVisible()

  await page.reload()
  await expect(page.getByLabel('Hours on Excavator')).toHaveValue('1210')
})

test('a visitor tests as driver and then as owner', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('button', { name: 'Test as driver' }).click()
  await expect(page.getByText('You are testing as a driver.')).toBeVisible()
  await page.getByLabel('Hours on Excavator').fill('1210')
  await page.getByRole('button', { name: 'Save' }).click()
  await expect(page.getByText('1210 h is saved.')).toBeVisible()
  await expect(page.getByText('Mark as done')).toHaveCount(0)

  await page.getByRole('button', { name: 'Leave the test' }).click()
  await page.getByRole('button', { name: 'Test as owner' }).click()
  await expect(page.getByText('You are testing as the owner.')).toBeVisible()
  // A new copy, so the driver's hours are not here.
  await expect(page.getByLabel('Hours on Excavator')).toHaveValue('1200')
  await page.getByRole('button', { name: /^Brake inspection/ }).click()
  await page.getByRole('button', { name: 'Mark as done', exact: true }).click()
  await expect(page.getByText('Brake inspection is marked as done.')).toBeVisible()
})
