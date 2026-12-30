import assert from 'node:assert/strict'
import { Cryptography as crypto } from '../bin/Release/net10.0/publish/wwwroot/main.mjs'

const message = new Uint8Array(33).fill(1)
const domain = new Uint8Array(2)
const tweak = new Uint8Array(16)
const key = crypto.GenerateLayeredKey()
const ciphertext = crypto.Encrypt(key, message, domain)
assert.deepEqual(crypto.Decrypt(key, ciphertext, domain), message)
assert.throws(() => crypto.Decrypt(key, ciphertext, message))

const storageKey = crypto.GenerateStorageKey()
const stored = crypto.EncryptStorage(storageKey, tweak, message)
assert.deepEqual(crypto.DecryptStorage(storageKey, tweak, stored), message)
assert.equal(crypto.DeriveEntropyKey(key, key.length, tweak, domain).length, key.length)
assert.equal(crypto.DerivePasswordKey(message, crypto.GenerateSalt(), key.length).length, key.length)

const recipient = crypto.GenerateExchangeKeyPair()
try {
    const [packet, secret] = crypto.Encapsulate(crypto.ExportPublicKey(recipient), domain)
    assert.deepEqual(crypto.Decapsulate(recipient, packet, domain), secret)
} finally {
    recipient.dispose()
}

const signer = crypto.GenerateSignatureKeyPair()
try {
    const publicKey = crypto.ExportPublicKey(signer)
    const signature = crypto.Sign(signer, message, domain)
    assert.equal(crypto.Verify(publicKey, message, signature, domain), true)
    assert.equal(crypto.Verify(publicKey, domain, signature, domain), false)
} finally {
    signer.dispose()
}
console.log('WASM cryptography checks passed.')
